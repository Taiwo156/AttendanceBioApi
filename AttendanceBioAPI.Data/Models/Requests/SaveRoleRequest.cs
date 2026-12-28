using System.ComponentModel.DataAnnotations;

namespace AttendanceBioAPI.Data.Models.Requests;

/// <summary>
/// Request to create or update a role and its permissions.
/// </summary>
public class SaveRoleRequest
{
    /// <summary>Display name for the role.</summary>
    [Required(ErrorMessage = "Role name is required.")]
    [StringLength(255, MinimumLength = 1, ErrorMessage = "Role name must be between 1 and 255 characters.")]
    public string RoleName { get; set; } = string.Empty;

    /// <summary>Optional description of the role.</summary>
    [StringLength(500, ErrorMessage = "Description cannot exceed 500 characters.")]
    public string? Description { get; set; }

    /// <summary>Rank from 1 to 100; higher outranks lower.</summary>
    [Range(1, 100, ErrorMessage = "Hierarchy must be between 1 and 100.")]
    public int? HierarchyLevel { get; set; }

    /// <summary>
    /// Permission keys to assign to this role.
    /// All permissions must exist in the permission catalog.
    /// Empty list is allowed (role with no permissions).
    /// </summary>
    [Required(ErrorMessage = "Permissions list is required.")]
    [MaxLength(100, ErrorMessage = "Cannot assign more than 100 permissions to a role.")]
    public List<string> Permissions { get; set; } = new();
}

/// <summary>
/// Request to update only the permissions of an existing role.
/// </summary>
public class UpdateRolePermissionsRequest
{
    /// <summary>
    /// Permission keys for this role.
    /// Empty list is allowed (removes all permissions from the role).
    /// </summary>
    [Required(ErrorMessage = "Permissions list is required.")]
    [MaxLength(100, ErrorMessage = "Cannot assign more than 100 permissions to a role.")]
    public List<string> Permissions { get; set; } = new();
}

/// <summary>
/// Request to assign roles to an employee.
/// </summary>
public class AssignEmployeeRolesRequest
{
    /// <summary>
    /// Role IDs to assign to the employee.
    /// Empty list removes all roles from the employee (they will have no permissions).
    /// </summary>
    [Required(ErrorMessage = "Role IDs list is required.")]
    [MaxLength(50, ErrorMessage = "Cannot assign more than 50 roles to an employee.")]
    public List<string> RoleIds { get; set; } = new();
}
