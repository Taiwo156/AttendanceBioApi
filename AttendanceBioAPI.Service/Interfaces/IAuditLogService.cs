namespace AttendanceBioAPI.Service.Interfaces;

using AttendanceBioAPI.Data.Models;
using System.Security.Claims;

/// <summary>
/// Service for recording and querying audit logs for security-sensitive operations.
/// </summary>
public interface IAuditLogService
{
    /// <summary>
    /// Log a permission change operation.
    /// </summary>
    Task LogPermissionChangeAsync(
        ClaimsPrincipal actor,
        string companyId,
        string targetEmployeeId,
        string operation,
        string? previousState = null,
        string? newState = null,
        string? errorMessage = null,
        CancellationToken ct = default);

    /// <summary>
    /// Log an access denied event.
    /// </summary>
    Task LogAccessDeniedAsync(
        ClaimsPrincipal? actor,
        string companyId,
        string resourceType,
        string resourceId,
        string reason,
        CancellationToken ct = default);

    /// <summary>
    /// Get audit logs for a specific employee's permission changes.
    /// </summary>
    Task<IReadOnlyList<AuditLog>> GetEmployeePermissionHistoryAsync(
        string companyId,
        string employeeId,
        int days = 30,
        CancellationToken ct = default);
}
