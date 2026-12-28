using System.Security.Claims;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Service.Interfaces;
using Microsoft.Extensions.Logging;

namespace AttendanceBioAPI.Service;

/// <summary>
/// Service for recording and querying audit logs for security-sensitive operations.
/// </summary>
public class AuditLogService : IAuditLogService
{
    private readonly IAuditLogRepository _repository;
    private readonly ILogger<AuditLogService> _logger;

    public AuditLogService(IAuditLogRepository repository, ILogger<AuditLogService> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    private static (string Id, string Name) GetActorInfo(ClaimsPrincipal? actor)
    {
        var id = actor?.FindFirstValue("username") ?? "Unknown";
        var name = actor?.FindFirstValue("name") 
            ?? actor?.FindFirstValue(ClaimTypes.Name) 
            ?? "Unknown";
        return (id, name);
    }

    public async Task LogPermissionChangeAsync(
        ClaimsPrincipal actor,
        string companyId,
        string targetEmployeeId,
        string operation,
        string? previousState = null,
        string? newState = null,
        string? errorMessage = null,
        CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(companyId))
                return;

            var (actorId, actorName) = GetActorInfo(actor);

            var log = new AuditLog
            {
                TimestampUtc = DateTime.UtcNow,
                CompanyId = companyId,
                ActorId = actorId,
                ActorName = actorName,
                ResourceId = targetEmployeeId,
                Action = operation,
                ResourceType = "Permission",
                PreviousState = previousState,
                NewState = newState,
                Status = string.IsNullOrEmpty(errorMessage) ? "Success" : "Failure",
                ErrorMessage = errorMessage
            };

            await _repository.CreateAsync(log, ct);
        }
        catch (Exception ex)
        {
            // Log audit failures but don't throw to prevent disruption of main operations
            _logger.LogError(ex, "Failed to create audit log for permission change.");
        }
    }

    public async Task LogAccessDeniedAsync(
        ClaimsPrincipal? actor,
        string companyId,
        string resourceType,
        string resourceId,
        string reason,
        CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(companyId))
                return;

            var (actorId, actorName) = GetActorInfo(actor);

            var log = new AuditLog
            {
                TimestampUtc = DateTime.UtcNow,
                CompanyId = companyId,
                ActorId = actorId,
                ActorName = actorName,
                ResourceId = resourceId,
                Action = "AccessDenied",
                ResourceType = resourceType,
                Status = "Denied",
                ErrorMessage = reason
            };

            await _repository.CreateAsync(log, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create audit log for access denied event.");
        }
    }

    public async Task<IReadOnlyList<AuditLog>> GetEmployeePermissionHistoryAsync(
        string companyId,
        string employeeId,
        int days = 30,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(companyId))
            throw new ArgumentException("Company ID cannot be null or empty.", nameof(companyId));

        if (string.IsNullOrWhiteSpace(employeeId))
            throw new ArgumentException("Employee ID cannot be null or empty.", nameof(employeeId));

        days = Math.Max(1, Math.Min(days, 365)); // Clamp between 1 and 365 days

        var fromUtc = DateTime.UtcNow.AddDays(-days);
        return await _repository.GetByResourceAsync(companyId, employeeId, fromUtc, pageSize: 100, ct: ct);
    }
}
