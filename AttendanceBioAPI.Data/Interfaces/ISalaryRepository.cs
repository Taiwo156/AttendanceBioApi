using AttendanceBioAPI.Data.Models;

namespace AttendanceBioAPI.Data.Interfaces;

public interface ISalaryRepository
{
    Task<string?> GetRulesJsonAsync(Tenant tenant);
    Task SaveRulesJsonAsync(Tenant tenant, string json, string user);

    Task<IReadOnlyList<PayComponent>> GetComponentsAsync(Tenant tenant);
    Task<bool> AddComponentAsync(Tenant tenant, PayComponent component);

    Task<IReadOnlyList<SalaryEmployee>> GetEmployeesAsync(Tenant tenant, string? employeeId = null);
    Task<IReadOnlyList<SalaryElement>> GetElementsAsync(Tenant tenant, string? employeeId = null);
    Task<IReadOnlyList<SalaryProfileRow>> GetProfilesAsync(Tenant tenant, string? employeeId = null);
    Task<IReadOnlyList<SalaryHistoryEntry>> GetHistoryAsync(Tenant tenant, string employeeId);

    /// <summary>
    /// Applies an approved change in one transaction: marks it approved and saves the earnings, deductions
    /// and tax profile. False when it is no longer waiting. Components in keepCodes are left as they are.
    /// </summary>
    Task<bool> SaveSalaryAsync(
        Tenant tenant, string employeeId, IReadOnlyList<SalaryElement> elements, IReadOnlyList<PayComponent> components,
        IReadOnlySet<string> taxableCodes, IReadOnlyCollection<string> keepCodes, string currency,
        SalaryProfileRow profile, SalaryHistoryEntry history, int pendingId);

    /// <summary>Records a change waiting for approval. Null when the employee already has one waiting.</summary>
    Task<int?> SubmitChangeAsync(Tenant tenant, string employeeId, SalaryHistoryEntry entry, string snapshotJson);

    Task<IReadOnlyList<SalaryChangeRow>> GetPendingChangesAsync(Tenant tenant, string? employeeId = null, int? id = null);

    /// <summary>Rejects or cancels a waiting change. False when it is no longer waiting.</summary>
    Task<bool> CloseChangeAsync(Tenant tenant, int id, string status, string decidedBy, string? comment);

    /// <summary>Employees whose most recent change, withdrawals aside, was rejected.</summary>
    Task<IReadOnlyList<SalaryRejection>> GetLatestRejectionsAsync(Tenant tenant);

    Task<IReadOnlyList<SalaryStructureRow>> GetStructuresAsync(Tenant tenant);
    Task SaveStructureAsync(Tenant tenant, string id, string name, IReadOnlyList<SalaryStructureRow> lines, IReadOnlySet<string> taxableCodes);
    Task DeleteStructureAsync(Tenant tenant, string id);
}
