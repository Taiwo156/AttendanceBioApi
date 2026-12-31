using AttendanceBioApi.Models;
using AttendanceBioApi.Models.Requests;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Data.Models.Request;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Security;
using Microsoft.AspNetCore.Http;

namespace AttendanceBioAPI.Service;

public class LeaveRequestService : ILeaveRequestService
{
    private readonly AttendanceBioAPI.Data.Interfaces.IWorkflowRepository _people;
    private readonly ILeaveRequestRepository _repository;
    private readonly ILeaveTypeRepository _leaveTypeRepository;
    private readonly IEmployeeRepository _employeeRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly ILeaveBalanceRepository _balanceRepository;

    private readonly IPermissionService _permissions;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IWorkflowService _workflow;

    public LeaveRequestService(
        ILeaveRequestRepository repository,
        ILeaveTypeRepository leaveTypeRepository,
        IEmployeeRepository employeeRepository,
        ICurrentUserService currentUserService,
        ILeaveBalanceRepository balanceRepository,
        IPermissionService permissions,
        IHttpContextAccessor httpContextAccessor,
        IWorkflowService workflow,
        AttendanceBioAPI.Data.Interfaces.IWorkflowRepository people)
    {
        _people = people;
        _workflow = workflow;
        _permissions = permissions;
        _httpContextAccessor = httpContextAccessor;
        _repository = repository;
        _leaveTypeRepository = leaveTypeRepository;
        _employeeRepository = employeeRepository;
        _currentUserService = currentUserService;
        _balanceRepository = balanceRepository;
    }

    public async Task<QueryFilterResult<LeaveRequest>> GetAllAsync(
        ListFilterRequest request, CancellationToken ct = default)
    {
        var result = await _repository.GetAllAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            request,
            await HasAnyAsync(Permissions.LeaveView, Permissions.LeaveManage)
                ? null : await _people.GetEmployeeIdAsync(Tenant, _currentUserService.Username),
            ct);

        await _workflow.DescribeAsync(result.Items.ToList());
        return result;
    }

    public async Task<IReadOnlyList<LeaveRequest>> GetAwaitingMeAsync()
    {
        var pending = await _repository.GetPendingAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId);

        await _workflow.DescribeAsync(pending.ToList());
        return pending.Where(r => r.CanDecide).ToList();
    }

    public async Task<IReadOnlyList<ProgressStep>?> GetProgressAsync(string requestId)
    {
        var leave = await GetByIdAsync(requestId);
        return leave is null ? null : await _workflow.GetProgressAsync(leave);
    }

    public async Task<LeaveRequest?> GetByIdAsync(string requestId)
    {
        var leave = await _repository.GetByIdAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            requestId);

        if (leave is null || await IsOwnAsync(leave.EmployeeId))
            return leave;

        return await HasAnyAsync(Permissions.LeaveView, Permissions.LeaveManage) || await _workflow.IsApproverAsync(leave)
            ? leave
            : null;
    }

    public async Task<(bool Success, string Message, string? RequestId)> CreateAsync(
        CreateLeaveRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.EmployeeId))
            return (false, "Employee is required.", null);

        if (!await IsOwnAsync(request.EmployeeId) && !await HasAnyAsync(Permissions.LeaveManage))
            return (false, "You can only request leave for yourself.", null);

        if (string.IsNullOrWhiteSpace(request.LeaveType))
            return (false, "Leave type is required.", null);

        if (request.DateTo.Date < request.DateFrom.Date)
            return (false, "End date cannot be before start date.", null);

        var employee = await _employeeRepository.GetByIdAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            request.EmployeeId);

        if (employee is null)
            return (false, "Employee not found.", null);

        var leaveType = await _leaveTypeRepository.GetByIdAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            request.LeaveType);

        if (leaveType is null)
            return (false, "Leave type not found.", null);

        if (leaveType.ActiveYN == false)
            return (false, "This leave type is not active.", null);

        var days = LeaveDays.Count(request.DateFrom, request.DateTo, leaveType.ExcludeWeekends == true);
        if (days == 0)
            return (false, "Those dates fall on a weekend, which this leave type does not count.", null);

        if (leaveType.MaximumDays.HasValue &&
            leaveType.MaximumDays.Value > 0 &&
            days > leaveType.MaximumDays.Value)
        {
            return (false,
                $"This leave type allows a maximum of {leaveType.MaximumDays.Value} days.",
                null);
        }

        var year = request.DateFrom.Year;

        var balance = await _balanceRepository.GetOneAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            request.EmployeeId,
            request.LeaveType,
            year);

        var entitled = balance?.EntitledDays ?? leaveType.MaximumDays ?? 0;
        var carried = balance?.CarriedOverDays ?? 0;
        var used = balance?.UsedDays ?? 0;
        var pending = balance?.PendingDays ?? 0;
        var remaining = entitled + carried - used - pending;

        if (remaining < days)
        {
            return (false,
                $"Insufficient balance: {remaining} day(s) remaining for " +
                $"{leaveType.Description ?? request.LeaveType}, but {days} requested.",
                null);
        }

        var overlaps = await _repository.OverlapsExistingAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            request.EmployeeId,
            request.DateFrom,
            request.DateTo,
            null);

        if (overlaps)
            return (false, "This employee already has leave on those dates.", null);

        var leaveRequest = new LeaveRequest
        {
            CompanyId = _currentUserService.CompanyId,
            DivisionId = _currentUserService.DivisionId,
            DepartmentId = _currentUserService.DepartmentId,
            RequestId = Guid.NewGuid().ToString(),
            EmployeeId = employee.EmployeeId,
            EmployeeName = employee.EmployeeName,
            LeaveType = request.LeaveType,
            DateFrom = request.DateFrom.Date,
            DateTo = request.DateTo.Date,
            DaysRequested = days,
            Reason = request.Reason,
            Status = "Pending",
            BranchCode = employee.BranchCode,
            RequestedAt = DateTime.UtcNow,
            RequestedBy = _currentUserService.UserId.ToString()
        };

        var created = await _repository.CreateAsync(leaveRequest);
        if (!created)
            return (false, "Failed to create leave request.", null);

        await StartApprovalAsync(leaveRequest);
        return (true, "Leave request created successfully.", leaveRequest.RequestId);
    }

    public async Task<(bool Success, string Message)> UpdateAsync(
        string requestId, UpdateLeaveRequest request)
    {
        var existing = await _repository.GetByIdAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            requestId);

        if (existing is null)
            return (false, "Leave request not found.");

        if (!await IsOwnAsync(existing.EmployeeId) && !await HasAnyAsync(Permissions.LeaveManage))
            return (false, "You can only edit your own leave.");

        if (existing.Status != "Pending")
            return (false, "Only pending requests can be edited.");

        if (request.DateTo.Date < request.DateFrom.Date)
            return (false, "End date cannot be before start date.");

        var leaveType = await _leaveTypeRepository.GetByIdAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            request.LeaveType);

        if (leaveType is null)
            return (false, "Leave type not found.");

        if (leaveType.ActiveYN == false)
            return (false, "This leave type is not active.");

        var days = LeaveDays.Count(request.DateFrom, request.DateTo, leaveType.ExcludeWeekends == true);
        if (days == 0)
            return (false, "Those dates fall on a weekend, which this leave type does not count.");

        if (leaveType.MaximumDays.HasValue &&
            leaveType.MaximumDays.Value > 0 &&
            days > leaveType.MaximumDays.Value)
        {
            return (false,
                $"This leave type allows a maximum of {leaveType.MaximumDays.Value} days.");
        }

        var overlaps = await _repository.OverlapsExistingAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            existing.EmployeeId,
            request.DateFrom,
            request.DateTo,
            requestId);

        if (overlaps)
            return (false, "This employee already has leave on those dates.");

        var balance = await _balanceRepository.GetOneAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            existing.EmployeeId,
            request.LeaveType,
            request.DateFrom.Year);

        var available = (balance?.EntitledDays ?? leaveType.MaximumDays ?? 0)
            + (balance?.CarriedOverDays ?? 0)
            - (balance?.UsedDays ?? 0)
            - (balance?.PendingDays ?? 0);

        // This request's own pending days are given back when it stays in the same balance.
        if (existing.LeaveType == request.LeaveType && existing.DateFrom.Year == request.DateFrom.Year)
            available += existing.DaysRequested ?? 0;

        if (days > available)
            return (false,
                $"Insufficient balance: {available} day(s) available for " +
                $"{leaveType.Description ?? request.LeaveType}, but {days} requested.");

        existing.LeaveType = request.LeaveType;
        existing.DateFrom = request.DateFrom.Date;
        existing.DateTo = request.DateTo.Date;
        existing.DaysRequested = days;
        existing.Reason = request.Reason;

        await _repository.UpdateAsync(existing);
        // What was approved has changed, so approval starts again.
        await StartApprovalAsync(existing);
        return (true, "Leave request updated successfully.");
    }

    public async Task<(bool Success, string Message)> ApproveAsync(string requestId)
    {
        var existing = await _repository.GetByIdAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            requestId);

        if (existing is null)
            return (false, "Leave request not found.");

        if (existing.Status != "Pending")
            return (false, "Only pending requests can be approved.");

        var step = await _workflow.DecideAsync(existing, approve: true, comment: null);
        if (step.Outcome == StepOutcome.Refused)
            return (false, step.Message);
        if (step.Outcome == StepOutcome.Advanced)
            return (true, step.Message);

        if (step.Outcome == StepOutcome.NoWorkflow && await CheckCanDecideAsync(existing) is { } denied)
            return (false, denied);

        var ok = await _repository.ApproveAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            requestId,
            _currentUserService.UserId.ToString());

        if (!ok && step.Outcome == StepOutcome.Final)
            await _workflow.ReopenAsync(step.StepId);

        return ok
            ? (true, "Leave request approved.")
            : (false, "Failed to approve leave request.");
    }

    public async Task<(bool Success, string Message)> RejectAsync(
        string requestId, DecideLeaveRequest request)
    {
        var existing = await _repository.GetByIdAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            requestId);

        if (existing is null)
            return (false, "Leave request not found.");

        if (existing.Status != "Pending")
            return (false, "Only pending requests can be rejected.");

        var step = await _workflow.DecideAsync(existing, approve: false, request.Reason);
        if (step.Outcome == StepOutcome.Refused)
            return (false, step.Message);

        if (step.Outcome == StepOutcome.NoWorkflow && await CheckCanDecideAsync(existing) is { } denied)
            return (false, denied);

        var ok = await _repository.RejectAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            requestId,
            _currentUserService.UserId.ToString(),
            request.Reason);

        if (ok)
            await _workflow.CloseAsync(requestId);
        else if (step.Outcome == StepOutcome.Final)
            await _workflow.ReopenAsync(step.StepId);

        return ok
            ? (true, "Leave request rejected.")
            : (false, "Failed to reject leave request.");
    }

    public async Task<(bool Success, string Message)> CancelAsync(string requestId)
    {
        var existing = await _repository.GetByIdAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            requestId);

        if (existing is null)
            return (false, "Leave request not found.");

        if (!await IsOwnAsync(existing.EmployeeId) && !await HasAnyAsync(Permissions.LeaveManage))
            return (false, "You can only cancel your own leave.");

        if (existing.Status != "Pending")
            return (false, "Only pending requests can be cancelled.");

        var ok = await _repository.CancelAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            requestId);

        if (ok)
            await _workflow.CloseAsync(requestId);

        return ok
            ? (true, "Leave request cancelled.")
            : (false, "Failed to cancel leave request.");
    }

    public async Task<(bool Success, string Message)> DeleteAsync(string requestId)
    {
        var existing = await _repository.GetByIdAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            requestId);

        if (existing is null)
            return (false, "Leave request not found.");

        var ok = await _repository.DeleteAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            requestId);

        if (ok)
            await _workflow.RemoveAsync(requestId);

        return ok
            ? (true, "Leave request deleted successfully.")
            : (false, "Failed to delete leave request.");
    }

    // A request left without its steps would skip the workflow, so it is withdrawn instead.
    private async Task StartApprovalAsync(LeaveRequest leave)
    {
        try
        {
            await _workflow.StartAsync(leave);
        }
        catch
        {
            await _repository.CancelAsync(leave.CompanyId, leave.DivisionId, leave.DepartmentId, leave.RequestId);
            throw;
        }
    }

    private Tenant Tenant => new(
        _currentUserService.CompanyId, _currentUserService.DivisionId, _currentUserService.DepartmentId);

    private Task<IReadOnlySet<string>> MeAsync() => _people.GetSameAsAsync(Tenant, _currentUserService.Username);

    private async Task<bool> IsOwnAsync(string? employeeId) =>
        employeeId is not null && (await MeAsync()).Contains(employeeId);

    private async Task<bool> HasAnyAsync(params string[] permissions)
    {
        var user = _httpContextAccessor.HttpContext!.User;
        var granted = await _permissions.GetUserPermissionsAsync(user);
        return granted.Contains(Permissions.All) || permissions.Any(granted.Contains);
    }

    // Returns null when allowed, otherwise the reason for refusal.
    private async Task<string?> CheckCanDecideAsync(LeaveRequest leave)
    {
        // Usernames are matched to employee IDs, as in the access-control tables.
        var me = await MeAsync();

        if (me.Contains(leave.EmployeeId) || (leave.RequestedBy is not null && me.Contains(leave.RequestedBy)))
            return "You cannot approve or reject leave that is yours or that you requested.";

        if (await HasAnyAsync(Permissions.LeaveManage))
            return null;

        if (!await HasAnyAsync(Permissions.LeaveApprove))
            return "You do not have permission to decide leave.";

        var employee = await _employeeRepository.GetByIdAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            leave.EmployeeId);

        return employee?.LineManagerEmployeeId is { } manager && me.Contains(manager)
            ? null
            : "You can only approve or reject leave for your direct reports.";
    }
}
