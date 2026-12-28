using System.Security.Claims;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Security;
using Microsoft.Extensions.Logging;

namespace AttendanceBioAPI.Service;

/// <summary>
/// Service for role-based permission management.
/// Handles role creation, assignment, and permission calculation.
/// Permissions are stored and inherited through roles.
/// </summary>
public class RolePermissionService : IRolePermissionService
{
    private readonly IRoleRepository _roleRepository;
    private readonly IPermissionService _permissions;
    private readonly IAuditLogService _auditLog;
    private readonly ILogger<RolePermissionService> _logger;
    private readonly ICurrentUserService _currentUserService;

    public RolePermissionService(
        IRoleRepository roleRepository,
        IPermissionService permissionService,
        IAuditLogService auditLog,
        ILogger<RolePermissionService> logger,
        ICurrentUserService currentUserService)
    {
        _roleRepository = roleRepository;
        _permissions = permissionService;
        _auditLog = auditLog;
        _logger = logger;
        _currentUserService = currentUserService;
    }

    // ==================== Role Management ====================

    /// <summary>
    /// Get all roles for the user's company.
    /// </summary>
    public async Task<IReadOnlyList<Role>> GetCompanyRolesAsync(
        ClaimsPrincipal user,
        bool activeOnly = true,
        CancellationToken ct = default)
    {
        var companyId = _currentUserService.GetCompanyId(user);
        if (string.IsNullOrWhiteSpace(companyId))
            throw new InvalidOperationException("User company ID not found in claims.");

        try
        {
            var roles = await _roleRepository.GetRolesByCompanyAsync(companyId, activeOnly, ct);
            return roles.Select(WithDefaults).OrderByDescending(r => r.HierarchyLevel).ThenBy(r => r.RoleName).ToList()!;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving roles for company {CompanyId}.", companyId);
            throw;
        }
    }

    /// <summary>
    /// Get a specific role with all its permissions.
    /// </summary>
    public async Task<Role?> GetRoleAsync(
        ClaimsPrincipal user,
        string roleId,
        CancellationToken ct = default)
    {
        var companyId = _currentUserService.GetCompanyId(user);
        if (string.IsNullOrWhiteSpace(companyId))
            throw new InvalidOperationException("User company ID not found in claims.");

        try
        {
            return await FindRoleAsync(companyId, roleId, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving role {RoleId} for company {CompanyId}.", roleId, companyId);
            throw;
        }
    }

    /// <summary>
    /// Create a new role with the specified permissions.
    /// </summary>
    public async Task<string> CreateRoleAsync(
        ClaimsPrincipal user,
        string roleName,
        string? description,
        IEnumerable<string> permissions,
        int? hierarchyLevel = null,
        CancellationToken ct = default)
    {
        var companyId = _currentUserService.GetCompanyId(user);
        if (string.IsNullOrWhiteSpace(companyId))
            throw new InvalidOperationException("User company ID not found in claims.");

        if (string.IsNullOrWhiteSpace(roleName))
            throw new ArgumentException("Role name cannot be empty.", nameof(roleName));

        await EnsureActorHoldsAsync(user, permissions, ct);
        await EnsureNotOutrankedAsync(user, companyId, ct, hierarchyLevel);

        var sameName = (await _roleRepository.GetRolesByCompanyAsync(companyId, false, ct))
            .Any(r => string.Equals(r.RoleName, roleName, StringComparison.OrdinalIgnoreCase));
        if (sameName)
            throw new ArgumentException($"A role named {roleName} already exists.");

        try
        {
            var roleId = await _roleRepository.CreateRoleAsync(
                companyId, roleName, description, permissions, hierarchyLevel, ct);

            _logger.LogInformation(
                "Role {RoleId} created by user {ActorId}. Name: {RoleName}, Permissions: {PermCount}",
                roleId, user.FindFirstValue("username"), roleName, permissions.Count());

            await _auditLog.LogPermissionChangeAsync(
                user, companyId, $"role:{roleId}",
                "CreateRole",
                newState: $"RoleName={roleName}, Permissions={string.Join(",", permissions)}",
                ct: ct);

            return roleId;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating role {RoleName}.", roleName);
            throw;
        }
    }

    /// <summary>
    /// Update a role's basic info and/or permissions.
    /// </summary>
    public async Task<bool> UpdateRoleAsync(
        ClaimsPrincipal user,
        string roleId,
        string? roleName = null,
        string? description = null,
        IEnumerable<string>? permissions = null,
        int? hierarchyLevel = null,
        CancellationToken ct = default)
    {
        var companyId = _currentUserService.GetCompanyId(user);
        if (string.IsNullOrWhiteSpace(companyId))
            throw new InvalidOperationException("User company ID not found in claims.");

        var current = await FindRoleAsync(companyId, roleId, ct);
        if (current is null)
            return false;

        // Must hold both what the role has now and what it is being given.
        await EnsureActorHoldsAsync(user, current.Permissions.Concat(permissions ?? Array.Empty<string>()), ct);
        await EnsureNotOutrankedAsync(user, companyId, ct, current.HierarchyLevel, hierarchyLevel);

        if (current.IsSystem && !string.IsNullOrWhiteSpace(roleName) &&
            !string.Equals(roleName, current.RoleName, StringComparison.Ordinal))
            throw new ArgumentException("Built-in roles cannot be renamed.");

        if (!string.IsNullOrWhiteSpace(roleName))
        {
            var taken = (await _roleRepository.GetRolesByCompanyAsync(companyId, false, ct))
                .Any(r => r.RoleID != roleId && string.Equals(r.RoleName, roleName, StringComparison.OrdinalIgnoreCase));
            if (taken)
                throw new ArgumentException($"A role named {roleName} already exists.");
        }

        try
        {
            var updated = await _roleRepository.UpdateRoleAsync(
                companyId, roleId, roleName, description, null, hierarchyLevel, ct);

            if (permissions != null)
            {
                await _roleRepository.UpdateRolePermissionsAsync(companyId, roleId, permissions, ct);
            }

            if (updated || permissions != null)
            {
                _logger.LogInformation(
                    "Role {RoleId} updated by user {ActorId}.",
                    roleId, user.FindFirstValue("username"));

                await _auditLog.LogPermissionChangeAsync(
                    user, companyId, $"role:{roleId}",
                    "UpdateRole",
                    newState: $"Name={roleName}, Permissions={string.Join(",", permissions ?? Array.Empty<string>())}",
                    ct: ct);
            }

            return updated;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating role {RoleId}.", roleId);
            throw;
        }
    }

    /// <summary>
    /// Update only the permissions for a role (replace all existing permissions).
    /// </summary>
    public async Task<bool> UpdateRolePermissionsAsync(
        ClaimsPrincipal user,
        string roleId,
        IEnumerable<string> permissions,
        CancellationToken ct = default)
    {
        var companyId = _currentUserService.GetCompanyId(user);
        if (string.IsNullOrWhiteSpace(companyId))
            throw new InvalidOperationException("User company ID not found in claims.");

        if (!await _roleRepository.RoleExistsAsync(companyId, roleId, activeOnly: false, ct))
            return false;

        var target = await FindRoleAsync(companyId, roleId, ct);
        await EnsureActorHoldsAsync(user, permissions.Concat(target!.Permissions), ct);
        await EnsureNotOutrankedAsync(user, companyId, ct, target.HierarchyLevel);

        try
        {
            var perms = permissions.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
            var result = await _roleRepository.UpdateRolePermissionsAsync(companyId, roleId, perms, ct);

            if (result)
            {
                _logger.LogInformation(
                    "Role {RoleId} permissions updated by user {ActorId}. New permissions: {Permissions}",
                    roleId, user.FindFirstValue("username"), string.Join(", ", perms));

                await _auditLog.LogPermissionChangeAsync(
                    user, companyId, $"role:{roleId}",
                    "UpdateRolePermissions",
                    newState: string.Join(",", perms),
                    ct: ct);
            }

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating permissions for role {RoleId}.", roleId);
            throw;
        }
    }

    /// <summary>
    /// Delete a role (cascades to remove employee assignments).
    /// </summary>
    public async Task<bool> DeleteRoleAsync(
        ClaimsPrincipal user,
        string roleId,
        CancellationToken ct = default)
    {
        var companyId = _currentUserService.GetCompanyId(user);
        if (string.IsNullOrWhiteSpace(companyId))
            throw new InvalidOperationException("User company ID not found in claims.");

        var current = await FindRoleAsync(companyId, roleId, ct);
        if (current is null)
            return false;

        await EnsureActorHoldsAsync(user, current.Permissions, ct);
        await EnsureNotOutrankedAsync(user, companyId, ct, current.HierarchyLevel);

        if (current.IsSystem)
            throw new ArgumentException("Built-in roles cannot be deleted.");

        try
        {
            var result = await _roleRepository.DeleteRoleAsync(companyId, roleId, ct);

            if (result)
            {
                _logger.LogInformation(
                    "Role {RoleId} deleted by user {ActorId}.",
                    roleId, user.FindFirstValue("username"));

                await _auditLog.LogPermissionChangeAsync(
                    user, companyId, $"role:{roleId}",
                    "DeleteRole",
                    ct: ct);
            }

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting role {RoleId}.", roleId);
            throw;
        }
    }

    // ==================== Employee Role Assignment ====================

    /// <summary>
    /// Get roles assigned to an employee.
    /// </summary>
    public async Task<IReadOnlyList<Role>> GetEmployeeRolesAsync(
        ClaimsPrincipal user,
        string employeeId,
        CancellationToken ct = default)
    {
        var companyId = _currentUserService.GetCompanyId(user);
        if (string.IsNullOrWhiteSpace(companyId))
            throw new InvalidOperationException("User company ID not found in claims.");

        try
        {
            var roles = await _roleRepository.GetEmployeeRolesAsync(companyId, employeeId, ct);
            return roles;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving roles for employee {EmployeeId}.", employeeId);
            throw;
        }
    }

    /// <summary>
    /// Get the effective permissions for an employee (union of all assigned roles' permissions).
    /// </summary>
    public async Task<IReadOnlySet<string>> GetEmployeeEffectivePermissionsAsync(
        ClaimsPrincipal user,
        string employeeId,
        CancellationToken ct = default)
    {
        var companyId = _currentUserService.GetCompanyId(user);
        if (string.IsNullOrWhiteSpace(companyId))
            throw new InvalidOperationException("User company ID not found in claims.");

        try
        {
            var perms = await _roleRepository.GetEmployeeEffectivePermissionsAsync(
                companyId, employeeId, ct);

            return perms;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving effective permissions for employee {EmployeeId}.", employeeId);
            throw;
        }
    }

    /// <summary>
    /// Assign roles to an employee (replaces all existing role assignments).
    /// Empty role list means the employee has no roles and therefore no permissions.
    /// </summary>
    public async Task<bool> AssignEmployeeRolesAsync(
        ClaimsPrincipal user,
        string employeeId,
        IEnumerable<string> roleIds,
        CancellationToken ct = default)
    {
        var companyId = _currentUserService.GetCompanyId(user);
        if (string.IsNullOrWhiteSpace(companyId))
            throw new InvalidOperationException("User company ID not found in claims.");

        if (string.IsNullOrWhiteSpace(employeeId))
            throw new ArgumentException("Employee ID cannot be empty.", nameof(employeeId));

        try
        {
            var roles = roleIds?.Where(r => !string.IsNullOrWhiteSpace(r)).ToList() ?? new List<string>();

            // Validate that all roles exist
            foreach (var roleId in roles)
            {
                var exists = await _roleRepository.RoleExistsAsync(companyId, roleId, activeOnly: false, ct);
                if (!exists)
                {
                    throw new ArgumentException($"Role {roleId} does not exist.", nameof(roleIds));
                }
            }

            var ranks = (await _roleRepository.GetEmployeeRolesAsync(companyId, employeeId, ct))
                .Select(r => WithDefaults(r).HierarchyLevel).ToList();

            foreach (var roleId in roles)
            {
                var role = await FindRoleAsync(companyId, roleId, ct);
                await EnsureActorHoldsAsync(user, role!.Permissions, ct);
                ranks.Add(role.HierarchyLevel);
            }

            await EnsureNotOutrankedAsync(user, companyId, ct, ranks.ToArray());

            // Verify employee exists
            var empExists = await _roleRepository.EmployeeExistsAsync(companyId, employeeId, ct);
            if (!empExists)
            {
                throw new ArgumentException($"Employee {employeeId} not found.", nameof(employeeId));
            }

            var assignedCount = await _roleRepository.AssignEmployeeRolesAsync(
                companyId, employeeId, roles, ct);

            _logger.LogInformation(
                "Employee {EmployeeId} assigned to {RoleCount} roles by user {ActorId}.",
                employeeId, assignedCount, user.FindFirstValue("username"));

            await _auditLog.LogPermissionChangeAsync(
                user, companyId, employeeId,
                "AssignRoles",
                newState: string.Join(",", roles),
                ct: ct);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error assigning roles to employee {EmployeeId}.", employeeId);
            throw;
        }
    }

    // ==================== Defaults and guards ====================

    /// <summary>
    /// Creates any default role the company does not have yet. Existing roles are left unchanged.
    /// </summary>
    public async Task<IReadOnlyList<string>> CreateDefaultRolesAsync(
        ClaimsPrincipal user,
        CancellationToken ct = default)
    {
        var existing = await GetCompanyRolesAsync(user, activeOnly: false, ct);

        // Existing roles with the same name keep their settings unless they have no app permissions yet.
        var pending = DefaultRoles.All
            .Select(d => (Default: d, Role: existing.FirstOrDefault(
                r => string.Equals(r.RoleName, d.Name, StringComparison.OrdinalIgnoreCase))))
            .Where(x => x.Role is null || x.Role.Permissions.Count == 0)
            .ToList();

        await EnsureActorHoldsAsync(user, pending.SelectMany(x => x.Default.Permissions), ct);

        foreach (var (role, current) in pending)
        {
            if (current is null)
                await CreateRoleAsync(user, role.Name, role.Description, role.Permissions, role.Level, ct);
            else
                await UpdateRolePermissionsAsync(user, current.RoleID, role.Permissions, ct);
        }

        return pending.Select(x => x.Default.Name).ToList();
    }

    // Built-in roles have a description and rank even before anyone edits them.
    private static Role WithDefaults(Role role)
    {
        var builtIn = DefaultRoles.All.FirstOrDefault(
            d => string.Equals(d.Name, role.RoleName, StringComparison.OrdinalIgnoreCase));

        if (builtIn != null)
        {
            role.IsSystem = true;
            role.Description ??= builtIn.Description;
            role.HierarchyLevel ??= builtIn.Level;
        }

        return role;
    }

    private async Task<Role?> FindRoleAsync(string companyId, string roleId, CancellationToken ct)
    {
        var role = await _roleRepository.GetRoleAsync(companyId, roleId, ct);
        return role is null ? null : WithDefaults(role);
    }

    // Someone with a ranked role cannot create, change or hand out a role ranked above it.
    private async Task EnsureNotOutrankedAsync(
        ClaimsPrincipal user, string companyId, CancellationToken ct, params int?[] levels)
    {
        var held = await _permissions.GetUserPermissionsAsync(user, ct);
        if (held.Contains(Permissions.All))
            return;

        var own = await _roleRepository.GetEmployeeRolesAsync(companyId, user.FindFirstValue("username")!, ct);
        var rank = own.Select(r => WithDefaults(r).HierarchyLevel).Max();

        if (rank != null && levels.Any(level => level > rank))
            throw new ArgumentException("You cannot manage a role ranked above your own.");
    }

    // Nobody may hand out a permission they do not have themselves.
    private async Task EnsureActorHoldsAsync(
        ClaimsPrincipal user,
        IEnumerable<string> permissions,
        CancellationToken ct)
    {
        var held = await _permissions.GetUserPermissionsAsync(user, ct);
        if (held.Contains(Permissions.All))
            return;

        var missing = permissions.FirstOrDefault(p => !held.Contains(p));
        if (missing != null)
            throw new ArgumentException($"You cannot grant a permission you do not have: {missing}");
    }
}
