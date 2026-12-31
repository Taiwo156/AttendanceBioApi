using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Service.Security;

namespace AttendanceBioAPI.Service;

/// <summary>
/// Who may decide a payroll approval. Nobody who prepared it, and nobody it pays extra, ever can,
/// full administrators included. The final approval needs the "Approve payroll" permission.
/// </summary>
internal static class ApprovalRouting
{
    public sealed record Route(string WaitingFor, bool CanDecide, RequestStep? Current, RequestStep? Next);

    public static async Task<Route> ResolveAsync(
        IWorkflowRepository workflows, Tenant tenant, string requestType, string requestId,
        string me, IReadOnlySet<string> granted, IReadOnlyCollection<string?> involved)
    {
        var full = granted.Contains(Permissions.All);
        var approves = full || granted.Contains(Permissions.PayrollApprove);
        var people = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in involved.OfType<string>())
            people.UnionWith(await workflows.GetSameAsAsync(tenant, name));
        bool Involved(string user) => people.Contains(user);
        var independent = !Involved(me);

        var steps = await workflows.GetRequestStepsAsync(tenant, requestType, new[] { requestId });
        var current = steps.FirstOrDefault(s => s.Status == "Pending");
        const string fallback = "someone else who can approve payroll";
        if (current is null)
            return new(fallback, independent && approves, null, null);

        var next = steps.FirstOrDefault(s => s.Status == "Pending" && s.StepNo > current.StepNo);
        var final = next is null;
        var approverRoles = final
            ? await workflows.GetRoleIdsWithPermissionAsync(tenant, Permissions.PayrollApprove)
            : Array.Empty<string>();

        var able = (await workflows.GetActiveLoginsAsync(tenant))
            .Where(u => current.ApproverType == ApproverTypes.Role
                ? u.RoleId?.ToString() == current.ApproverValue
                : Same(u.Username, current.ApproverValue))
            .Where(u => !Involved(u.Username))
            .Where(u => !final || approverRoles.Contains(u.RoleId?.ToString() ?? string.Empty))
            .ToList();

        // A step nobody is able to act on falls back to the payroll approvers, so nothing gets stuck.
        if (able.Count == 0)
            return new(fallback, independent && approves, current, next);

        var label = current.ApproverType == ApproverTypes.Role
            ? (await workflows.GetRolesAsync(tenant)).FirstOrDefault(r => r.Id == current.ApproverValue)?.Name ?? "a role"
            : able[0].Name;
        if (steps.Count > 1)
            label += $" (step {current.StepNo} of {steps.Count})";

        var named = able.Any(u => Same(u.Username, me)) && (!final || approves);
        return new(label, independent && (full || named), current, next);
    }

    /// <summary>Payroll approvers are a role or a named person.</summary>
    public static async Task ValidateAsync(IWorkflowRepository workflows, Tenant tenant, IReadOnlyList<WorkflowStep> steps)
    {
        if (steps.Count > 10)
            throw new ArgumentException("A workflow can have at most 10 steps.");

        var roles = await workflows.GetRolesAsync(tenant);
        var users = await workflows.GetActiveLoginsAsync(tenant);

        for (var i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            var valid = step.ApproverType switch
            {
                ApproverTypes.Role => roles.Any(r => r.Id == step.ApproverValue),
                ApproverTypes.User => users.Any(u => Same(u.Username, step.ApproverValue)),
                _ => false
            };

            if (!valid)
                throw new ArgumentException($"Choose who approves step {i + 1}.");

            step.MinDays = null;
        }

        if (steps.Count == 0)
            return;

        var approverRoles = await workflows.GetRoleIdsWithPermissionAsync(tenant, Permissions.PayrollApprove);
        var last = steps[^1];
        var mayApprove = last.ApproverType == ApproverTypes.Role
            ? approverRoles.Contains(last.ApproverValue!)
            : users.Any(u => Same(u.Username, last.ApproverValue) && approverRoles.Contains(u.RoleId?.ToString() ?? string.Empty));
        if (!mayApprove)
            throw new ArgumentException("The last step must be someone whose role has \"Approve payroll\".");
    }

    private static bool Same(string? a, string? b) => a is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
