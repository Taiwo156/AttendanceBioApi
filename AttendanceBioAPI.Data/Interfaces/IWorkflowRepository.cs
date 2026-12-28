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
    Task<IReadOnlyList<ApproverRole>> GetRolesAsync(Tenant tenant);
}
