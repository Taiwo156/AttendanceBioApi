using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Security;
using Microsoft.AspNetCore.Http;

namespace AttendanceBioAPI.Service;

/// <summary>
/// Leave approval workflows. A request keeps a copy of the steps it started with, so editing
/// the workflow does not change requests already waiting. With no workflow set up, the line
/// manager or anyone who manages leave decides.
/// </summary>
public class WorkflowService : IWorkflowService
{
    private const string Leave = "Leave";

    private readonly IWorkflowRepository _repository;
    private readonly IEmployeeRepository _employees;
    private readonly ICurrentUserService _current;
    private readonly IPermissionService _permissions;
    private readonly IAuditLogService _auditLog;
    private readonly IHttpContextAccessor _http;

    public WorkflowService(
        IWorkflowRepository repository,
        IEmployeeRepository employees,
        ICurrentUserService current,
        IPermissionService permissions,
        IAuditLogService auditLog,
        IHttpContextAccessor http)
    {
        _repository = repository;
        _employees = employees;
        _current = current;
        _permissions = permissions;
        _auditLog = auditLog;
        _http = http;
    }

    private Tenant Tenant => new(_current.CompanyId, _current.DivisionId, _current.DepartmentId);

    public Task<IReadOnlyList<WorkflowStep>> GetLeaveStepsAsync() => _repository.GetStepsAsync(Tenant, Leave);

    public async Task<ApproverOptions> GetApproverOptionsAsync() => new(
        await _repository.GetRolesAsync(Tenant),
        await _repository.GetActiveLoginsAsync(Tenant));

    public async Task SaveLeaveStepsAsync(IReadOnlyList<WorkflowStep> steps)
    {
        var options = await GetApproverOptionsAsync();

        for (var i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            var valid = step.ApproverType switch
            {
                ApproverTypes.LineManager => true,
                ApproverTypes.Role => options.Roles.Any(r => r.Id == step.ApproverValue),
                ApproverTypes.User => options.Users.Any(u => Same(u.Username, step.ApproverValue)),
                _ => false
            };

            if (!valid)
                throw new ArgumentException($"Choose who approves step {i + 1}.");

            if (step.ApproverType == ApproverTypes.LineManager)
                step.ApproverValue = null;
        }

        await _repository.SaveStepsAsync(Tenant, Leave, steps);
        await _auditLog.LogPermissionChangeAsync(
            _http.HttpContext!.User, _current.CompanyId, "workflow:leave", "UpdateWorkflow");
    }

    public async Task StartAsync(LeaveRequest leave)
    {
        var applicable = (await _repository.GetStepsAsync(Tenant, Leave))
            .Where(s => s.MinDays is null || (leave.DaysRequested ?? 0) >= s.MinDays)
            .ToList();

        await _repository.ReplaceRequestStepsAsync(Tenant, Leave, leave.RequestId, applicable);
    }

    public Task CloseAsync(string requestId) => _repository.SkipPendingAsync(Tenant, Leave, requestId);

    public Task RemoveAsync(string requestId) =>
        _repository.ReplaceRequestStepsAsync(Tenant, Leave, requestId, Array.Empty<WorkflowStep>());

    public async Task DescribeAsync(IReadOnlyCollection<LeaveRequest> requests)
    {
        var pending = requests.Where(r => r.Status == "Pending").ToList();
        if (pending.Count == 0)
            return;

        var context = await LoadContextAsync();
        var steps = (await _repository.GetRequestStepsAsync(Tenant, Leave, pending.Select(r => r.RequestId).ToList()))
            .ToLookup(s => s.RequestId);

        foreach (var leave in pending)
        {
            var all = steps[leave.RequestId].ToList();
            var current = all.FirstOrDefault(s => s.Status == "Pending");
            var manager = await LineManagerAsync(context, leave.EmployeeId);

            if (current is null)
            {
                var direct = Login(context, manager);
                leave.WaitingFor = direct?.Name ?? "HR";
                leave.CanDecide = !Involved(context, leave) &&
                    (context.ManagesLeave || (context.ApprovesLeave && Same(manager, _current.Username)));
                continue;
            }

            var approver = Resolve(context, current.ApproverType, current.ApproverValue, leave.EmployeeId, manager);
            var position = all.Count > 1 ? $" (step {current.StepNo} of {all.Count})" : "";
            leave.WaitingFor = approver.Label + position;
            leave.CanDecide = approver.CanDecide && !Involved(context, leave);
        }
    }

    public async Task<IReadOnlyList<ProgressStep>> GetProgressAsync(LeaveRequest leave)
    {
        var context = await LoadContextAsync();
        var manager = await LineManagerAsync(context, leave.EmployeeId);
        var steps = await _repository.GetRequestStepsAsync(Tenant, Leave, new[] { leave.RequestId });

        return steps.Select(s => new ProgressStep(
            s.StepNo,
            Resolve(context, s.ApproverType, s.ApproverValue, leave.EmployeeId, manager).Label,
            s.Status,
            s.DecidedBy is null ? null : Login(context, s.DecidedBy)?.Name ?? s.DecidedBy,
            s.DecidedAt,
            s.Comment)).ToList();
    }

    public async Task<bool> IsApproverAsync(LeaveRequest leave)
    {
        var context = await LoadContextAsync();
        var manager = await LineManagerAsync(context, leave.EmployeeId);
        var steps = await _repository.GetRequestStepsAsync(Tenant, Leave, new[] { leave.RequestId });

        return steps.Any(s => Same(s.DecidedBy, _current.Username) ||
            Resolve(context, s.ApproverType, s.ApproverValue, leave.EmployeeId, manager).CanDecide);
    }

    public async Task<StepDecision> DecideAsync(LeaveRequest leave, bool approve, string? comment)
    {
        var steps = await _repository.GetRequestStepsAsync(Tenant, Leave, new[] { leave.RequestId });
        var current = steps.FirstOrDefault(s => s.Status == "Pending");
        if (current is null)
            return new(StepOutcome.NoWorkflow, string.Empty);

        var context = await LoadContextAsync();
        if (Involved(context, leave))
            return new(StepOutcome.Refused, "You cannot approve or reject leave that is yours or that you requested.");

        var manager = await LineManagerAsync(context, leave.EmployeeId);
        var approver = Resolve(context, current.ApproverType, current.ApproverValue, leave.EmployeeId, manager);

        if (!approver.CanDecide)
            return new(StepOutcome.Refused, $"This request is waiting for {approver.Label}.");

        if (!await _repository.DecideStepAsync(
                current.Id, approve ? "Approved" : "Rejected", _current.Username,
                comment?.Length > 500 ? comment[..500] : comment))
            return new(StepOutcome.Refused, "Someone else has just decided this step.");

        var next = steps.FirstOrDefault(s => s.Status == "Pending" && s.StepNo > current.StepNo);
        if (approve && next is not null)
        {
            var label = Resolve(context, next.ApproverType, next.ApproverValue, leave.EmployeeId, manager).Label;
            return new(StepOutcome.Advanced, $"Approved. Now waiting for {label}.", current.Id);
        }

        return new(StepOutcome.Final, string.Empty, current.Id);
    }

    public Task ReopenAsync(int stepId) => _repository.ReopenStepAsync(stepId);

    // ---- Who approves ----

    private sealed record Context(
        IReadOnlyList<ApproverLogin> Logins,
        IReadOnlyList<ApproverRole> Roles,
        bool IsFullAdmin,
        bool ManagesLeave,
        bool ApprovesLeave,
        IReadOnlySet<string> Me)
    {
        public Dictionary<string, string?> Managers { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private async Task<Context> LoadContextAsync()
    {
        var granted = await _permissions.GetUserPermissionsAsync(_http.HttpContext!.User);
        var full = granted.Contains(Permissions.All);

        return new Context(
            await _repository.GetActiveLoginsAsync(Tenant),
            await _repository.GetRolesAsync(Tenant),
            full,
            full || granted.Contains(Permissions.LeaveManage),
            full || granted.Contains(Permissions.LeaveApprove),
            await _repository.GetSameAsAsync(Tenant, _current.Username));
    }

    private async Task<string?> LineManagerAsync(Context context, string employeeId)
    {
        if (!context.Managers.TryGetValue(employeeId, out var manager))
        {
            var employee = await _employees.GetByIdAsync(
                _current.CompanyId, _current.DivisionId, _current.DepartmentId, employeeId);
            manager = employee?.LineManagerEmployeeId;

            // The manager is stored by employee ID, which may not be their login name.
            if (manager is not null && Login(context, manager) is null)
            {
                var names = await _repository.GetSameAsAsync(Tenant, manager);
                manager = context.Logins.FirstOrDefault(u => names.Contains(u.Username))?.Username ?? manager;
            }

            context.Managers[employeeId] = manager;
        }

        return manager;
    }

    /// <summary>Whether the signed-in user is the person on leave or whoever entered the request.</summary>
    private static bool Involved(Context context, LeaveRequest leave) =>
        context.Me.Contains(leave.EmployeeId) || (leave.RequestedBy is not null && context.Me.Contains(leave.RequestedBy));

    private static ApproverLogin? Login(Context context, string? username) =>
        context.Logins.FirstOrDefault(u => Same(u.Username, username));

    // When a step has nobody able to act on it (no line manager, an empty role, the requester
    // themselves), whoever manages leave decides it so the request cannot get stuck.
    // A full administrator can always step in. Nobody decides their own leave.
    private (string Label, bool CanDecide) Resolve(
        Context context, string type, string? value, string requester, string? lineManager)
    {
        var approvers = type switch
        {
            ApproverTypes.LineManager => context.Logins.Where(u => Same(u.Username, lineManager)),
            ApproverTypes.Role => context.Logins.Where(u => u.RoleId?.ToString() == value),
            _ => context.Logins.Where(u => Same(u.Username, value))
        };
        var able = approvers.Where(u => !Same(u.Username, requester)).ToList();

        var label = type switch
        {
            ApproverTypes.LineManager => able.Count > 0 ? $"{able[0].Name} (line manager)" : "HR (no line manager)",
            ApproverTypes.Role => context.Roles.FirstOrDefault(r => r.Id == value)?.Name is { } role
                ? able.Count > 0 ? role : $"HR (nobody has the {role} role)"
                : "HR (role removed)",
            _ => able.Count > 0 ? able[0].Name : "HR (approver unavailable)"
        };

        var mine = able.Count > 0
            ? able.Any(u => Same(u.Username, _current.Username))
            : context.ManagesLeave;

        return (label, !context.Me.Contains(requester) && (mine || context.IsFullAdmin));
    }

    private static bool Same(string? a, string? b) =>
        a is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
