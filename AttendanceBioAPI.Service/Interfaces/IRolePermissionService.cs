using System.Security.Claims;
using AttendanceBioAPI.Data.Models;

namespace AttendanceBioAPI.Service.Interfaces;

/// <summary>
/// Service for role-based permission management.
/// Permissions are grouped into roles, and employees are assigned roles.
/// Employees' effective permissions are the union of all their assigned roles' permissions.
/// </summary>
public interface IRolePermissionService
{
    // ==================== Role Management ====================

    /// <summary>Get all roles in the user's company.</summary>
    Task<IReadOnlyList<Role>> GetCompanyRolesAsync(
        ClaimsPrincipal user,
        bool activeOnly = true,
        CancellationToken ct = default);

    /// <summary>Get a specific role with all its permissions.</summary>
    Task<Role?> GetRoleAsync(
        ClaimsPrincipal user,
        string roleId,
        CancellationToken ct = default);

    /// <summary>Create a new role with permissions.</summary>
    Task<string> CreateRoleAsync(
        ClaimsPrincipal user,
        string roleName,
        string? description,
        IEnumerable<string> permissions,
        int? hierarchyLevel = null,
        CancellationToken ct = default);

    /// <summary>Update a role's basic info and/or permissions.</summary>
    Task<bool> UpdateRoleAsync(
        ClaimsPrincipal user,
        string roleId,
        string? roleName = null,
        string? description = null,
        IEnumerable<string>? permissions = null,
        int? hierarchyLevel = null,
        CancellationToken ct = default);

    /// <summary>Update only the permissions of a role (replaces all permissions).</summary>
    Task<bool> UpdateRolePermissionsAsync(
        ClaimsPrincipal user,
        string roleId,
        IEnumerable<string> permissions,
        CancellationToken ct = default);

    /// <summary>Delete a role and unassign it from all employees.</summary>
    Task<bool> DeleteRoleAsync(
        ClaimsPrincipal user,
        string roleId,
        CancellationToken ct = default);

    // ==================== Employee Role Assignment ====================

    /// <summary>Get all roles assigned to an employee.</summary>
    Task<IReadOnlyList<Role>> GetEmployeeRolesAsync(
        ClaimsPrincipal user,
        string employeeId,
        CancellationToken ct = default);

    /// <summary>Get employee's effective permissions (union of all assigned roles' permissions).</summary>
    Task<IReadOnlySet<string>> GetEmployeeEffectivePermissionsAsync(
        ClaimsPrincipal user,
        string employeeId,
        CancellationToken ct = default);

    /// <summary>
    /// Assign roles to an employee (replaces all existing assignments).
    /// Empty list removes all roles from the employee (they will have no permissions).
    /// </summary>
    Task<bool> AssignEmployeeRolesAsync(
        ClaimsPrincipal user,
        string employeeId,
        IEnumerable<string> roleIds,
        CancellationToken ct = default);

    /// <summary>Create any missing default roles for the user's company.</summary>
    Task<IReadOnlyList<string>> CreateDefaultRolesAsync(
        ClaimsPrincipal user, CancellationToken ct = default);
}
