namespace AttendanceBioAPI.Data.Models;

/// <summary>
/// Audit log entry for security-sensitive operations on permissions.
/// </summary>
public class AuditLog
{
    /// <summary>
    /// Unique identifier for the audit log entry.
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    /// Timestamp in UTC when the action occurred.
    /// </summary>
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Company ID for multi-tenant isolation.
    /// </summary>
    public string CompanyId { get; set; } = string.Empty;

    /// <summary>
    /// ID of the user/actor performing the operation.
    /// </summary>
    public string ActorId { get; set; } = string.Empty;

    /// <summary>
    /// Name/username of the actor for readability.
    /// </summary>
    public string ActorName { get; set; } = string.Empty;

    /// <summary>
    /// ID of the resource being modified (e.g., employee ID).
    /// </summary>
    public string ResourceId { get; set; } = string.Empty;

    /// <summary>
    /// Type of audit action: Create, Update, Delete, View, etc.
    /// </summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>
    /// Resource type being audited: Permission, User, Role, etc.
    /// </summary>
    public string ResourceType { get; set; } = "Permission";

    /// <summary>
    /// Previous state of the resource (JSON format recommended).
    /// </summary>
    public string? PreviousState { get; set; }

    /// <summary>
    /// New state of the resource (JSON format recommended).
    /// </summary>
    public string? NewState { get; set; }

    /// <summary>
    /// IP address of the request source (if available).
    /// </summary>
    public string? IpAddress { get; set; }

    /// <summary>
    /// HTTP method used (GET, POST, PUT, DELETE, etc.)
    /// </summary>
    public string? HttpMethod { get; set; }

    /// <summary>
    /// API endpoint that was called.
    /// </summary>
    public string? Endpoint { get; set; }

    /// <summary>
    /// Status of the operation: Success, Failure, Unauthorized, etc.
    /// </summary>
    public string Status { get; set; } = "Success";

    /// <summary>
    /// Error message if the operation failed.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Additional context or notes about the operation.
    /// </summary>
    public string? Notes { get; set; }
}
