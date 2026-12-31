using AttendanceBioAPI.Data.Models;

namespace AttendanceBioAPI.Data.Interfaces;

public record Tenant(string CompanyId, string DivisionId, string DepartmentId);

public interface IWorkflowRepository
{
    Task<IReadOnlyList<WorkflowStep>> GetStepsAsync(Tenant tenant, string requestType);
    Task SaveStepsAsync(Tenant tenant, string requestType, IReadOnlyList<WorkflowStep> steps);

    Task<IReadOnlyList<RequestStep>> GetRequestStepsAsync(Tenant tenant, string requestType, IReadOnlyCollection<string> requestIds);

    /// <summary>Replaces the request's steps; an empty list just removes them.</summary>
    Task ReplaceRequestStepsAsync(Tenant tenant, string requestType, string requestId, IReadOnlyList<WorkflowStep> steps);

    /// <summary>Records a decision on a step still pending. False when someone else got there first.</summary>
    Task<bool> DecideStepAsync(int id, string status, string decidedBy, string? comment);

    Task ReopenStepAsync(int id);
    Task SkipPendingAsync(Tenant tenant, string requestType, string requestId);

    Task<IReadOnlyList<ApproverLogin>> GetActiveLoginsAsync(Tenant tenant);

    /// <summary>
    /// Every name one person goes by: the given one, their employee ID, their login name and their user key.
    /// A login is not always the employee ID, so "is this me?" must be asked of all of them.
    /// </summary>
    Task<IReadOnlySet<string>> GetSameAsAsync(Tenant tenant, string name);

    /// <summary>The employee record behind a login, or the login name itself when there is none.</summary>
    Task<string> GetEmployeeIdAsync(Tenant tenant, string username);
    Task<IReadOnlyList<ApproverRole>> GetRolesAsync(Tenant tenant);
    Task<IReadOnlyList<string>> GetRoleIdsWithPermissionAsync(Tenant tenant, string permission);
}
