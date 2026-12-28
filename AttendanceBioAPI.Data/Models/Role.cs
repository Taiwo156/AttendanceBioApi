namespace AttendanceBioAPI.Data.Models;

/// <summary>
/// Represents a role that groups permissions together.
/// Employees are assigned roles, and inherit all permissions from their assigned roles.
/// Multiple roles per employee are allowed; permissions combine as a union.
/// </summary>
public class Role
{
    /// <summary>Unique role identifier within company scope.</summary>
    public string RoleID { get; set; } = string.Empty;

    /// <summary>Company ID this role belongs to.</summary>
    public string CompanyID { get; set; } = string.Empty;

    /// <summary>Display name for the role (e.g., "Manager", "Viewer").</summary>
    public string RoleName { get; set; } = string.Empty;

    /// <summary>Optional description of the role's purpose and typical use cases.</summary>
    public string? Description { get; set; }

    /// <summary>Whether this role is currently available for assignment.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Utc timestamp when created.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Utc timestamp of last modification.</summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>Permissions granted to this role (populated on retrieval).</summary>
    public List<string> Permissions { get; set; } = new();

    /// <summary>Rank of the role; higher outranks lower.</summary>
    public int? HierarchyLevel { get; set; }

    /// <summary>Number of users holding the role.</summary>
    public int UserCount { get; set; }

    /// <summary>One of the built-in roles, which cannot be renamed or deleted.</summary>
    public bool IsSystem { get; set; }

    /// <summary>The role also has access outside this application, so it is never renamed or deleted here.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasOtherAccess { get; set; }
}

/// <summary>
/// Represents the assignment of a role to an employee.
/// Multiple roles can be assigned to a single employee.
/// </summary>
public class EmployeeRole
{
    public string EmployeeID { get; set; } = string.Empty;
    public string CompanyID { get; set; } = string.Empty;
    public string RoleID { get; set; } = string.Empty;
    public DateTime AssignedAt { get; set; }
}

/// <summary>
/// Summary of an employee's assigned roles and effective permissions.
/// Used for display in the access control UI.
/// </summary>
public class AccessUserRoleSummary
{
    public string EmployeeId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<string> AssignedRoleIds { get; set; } = new();
    public List<string> EffectivePermissions { get; set; } = new();
}

/// <summary>
/// Internal model: role with its permissions (for calculations).
/// </summary>
public class RoleWithPermissions
{
    public string RoleID { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public List<string> Permissions { get; set; } = new();
}
