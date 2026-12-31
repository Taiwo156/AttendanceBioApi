using AttendanceBioAPI.Data.Models;

namespace AttendanceBioAPI.Data.Interfaces;

public interface IPaymentDetailsRepository
{
    /// <summary>Null when the employee does not exist.</summary>
    Task<PaymentDetailsRow?> GetAsync(Tenant tenant, string employeeId);
    Task<IReadOnlyList<string>> GetPfaNamesAsync(Tenant tenant);
    Task SaveIdsAsync(Tenant tenant, string employeeId, StatutoryIds ids, string user);

    /// <summary>Records a change waiting for approval. Null when one is already waiting.</summary>
    Task<int?> SubmitAsync(Tenant tenant, string employeeId, string user, string currentJson, string proposedJson);
    Task<IReadOnlyList<PaymentChangeRow>> GetPendingAsync(Tenant tenant, string? employeeId = null, int? id = null);
    Task<bool> CloseAsync(Tenant tenant, int id, string status, string decidedBy, string? comment);

    /// <summary>Marks the change approved and applies it, in one transaction. False when it is no longer waiting.</summary>
    Task<bool> ApproveAsync(
        Tenant tenant, int id, string employeeId, GuardedDetails details, string changedBy, string decidedBy, string? comment);
}
