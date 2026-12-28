using AttendanceBioAPI.Data.Models;

namespace AttendanceBioAPI.Data.Interfaces;

/// <summary>
/// Repository for role-based access control operations.
/// Manages roles, role-permission associations, and employee-role assignments.
/// </summary>
public interface IRoleRepository
{
    /// <summary>
    /// Get all roles for a company, optionally filtered by active status.
    /// </summary>
    Task<IReadOnlyList<Role>> GetRolesByCompanyAsync(
        string companyId,
        bool activeOnly = true,
        CancellationToken ct = default);

    /// <summary>
    /// Get a specific role with its permissions.
    /// </summary>
    Task<Role?> GetRoleAsync(
        string companyId,
        string roleId,
        CancellationToken ct = default);

    /// <summary>
    /// Create a new role and assign permissions to it.
    /// </summary>
    /// <returns>The newly created role ID.</returns>
    Task<string> CreateRoleAsync(
        string companyId,
        string roleName,
        string? description,
        IEnumerable<string> permissionKeys,
        int? hierarchyLevel = null,
        CancellationToken ct = default);

    /// <summary>
    /// Update a role's basic info (name, description, active status).
    /// Does not modify permissions; use UpdateRolePermissionsAsync for that.
    /// </summary>
    Task<bool> UpdateRoleAsync(
        string companyId,
        string roleId,
        string? roleName = null,
        string? description = null,
        bool? isActive = null,
        int? hierarchyLevel = null,
        CancellationToken ct = default);

    /// <summary>
    /// Replace all permissions for a role.
    /// </summary>
    /// <param name="permissionKeys">New set of permissions. Empty list removes all permissions.</param>
    /// <returns>True if updated; false if role not found.</returns>
    Task<bool> UpdateRolePermissionsAsync(
        string companyId,
        string roleId,
        IEnumerable<string> permissionKeys,
        CancellationToken ct = default);

    /// <summary>
    /// Delete a role (cascades to remove employee assignments and permissions).
    /// </summary>
    Task<bool> DeleteRoleAsync(
        string companyId,
        string roleId,
        CancellationToken ct = default);

    /// <summary>
    /// Get all roles assigned to an employee.
    /// </summary>
    Task<IReadOnlyList<Role>> GetEmployeeRolesAsync(
        string companyId,
        string employeeId,
        CancellationToken ct = default);

    /// <summary>
    /// Assign roles to an employee (replaces existing assignments).
    /// </summary>
    /// <param name="roleIds">New set of roles. Empty list removes all role assignments.</param>
    /// <returns>Number of roles assigned.</returns>
    Task<int> AssignEmployeeRolesAsync(
        string companyId,
        string employeeId,
        IEnumerable<string> roleIds,
        CancellationToken ct = default);

    /// <summary>
    /// Get effective permissions for an employee (union of all assigned roles' permissions).
    /// Useful for authorization checks but prefer to cache this in memory.
    /// </summary>
    Task<IReadOnlySet<string>> GetEmployeeEffectivePermissionsAsync(
        string companyId,
        string employeeId,
        CancellationToken ct = default);

    /// <summary>
    /// Check if a role exists and is active.
    /// </summary>
    Task<bool> RoleExistsAsync(
        string companyId,
        string roleId,
        bool activeOnly = true,
        CancellationToken ct = default);

    /// <summary>
    /// Check if an employee exists in the company.
    /// </summary>
    Task<bool> EmployeeExistsAsync(
        string companyId,
        string employeeId,
        CancellationToken ct = default);

    /// <summary>Union of permissions from the employee's active roles.</summary>
    Task<IReadOnlySet<string>> GetActiveRolePermissionsAsync(
        string companyId, string employeeId, CancellationToken ct = default);
}
