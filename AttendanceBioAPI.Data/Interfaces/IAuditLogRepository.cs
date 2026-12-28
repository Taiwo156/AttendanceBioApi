using AttendanceBioAPI.Data.Models;

namespace AttendanceBioAPI.Data.Interfaces;

/// <summary>
/// Repository for accessing and storing audit logs.
/// </summary>
public interface IAuditLogRepository
{
    Task<IReadOnlyList<AuditLog>> GetRecentAsync(string companyId, int count, CancellationToken ct = default);

    /// <summary>
    /// Create and store a new audit log entry.
    /// </summary>
    Task<long> CreateAsync(AuditLog entry, CancellationToken ct = default);

    /// <summary>
    /// Get audit logs for a specific resource within a date range.
    /// </summary>
    Task<IReadOnlyList<AuditLog>> GetByResourceAsync(
        string companyId, string resourceId, 
        DateTime? fromUtc = null, DateTime? toUtc = null,
        int pageSize = 100, CancellationToken ct = default);

    /// <summary>
    /// Get audit logs performed by a specific actor.
    /// </summary>
    Task<IReadOnlyList<AuditLog>> GetByActorAsync(
        string companyId, string actorId,
        DateTime? fromUtc = null, DateTime? toUtc = null,
        int pageSize = 100, CancellationToken ct = default);
}
