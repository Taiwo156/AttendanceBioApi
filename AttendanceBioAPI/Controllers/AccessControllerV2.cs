using AttendanceBioApi.Common.Responses;
using AttendanceBioApi.Security;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceBioApi.Controllers;

/// <summary>
/// RESTful API for role-based access control.
/// Manages roles, role permissions, employee role assignments, and effective permissions.
/// </summary>
[ApiController]
[Route("api/access")]
[Authorize]
public class AccessControllerV2 : ControllerBase
{
    private readonly IRolePermissionService _roleService;
    private readonly ILogger<AccessControllerV2> _logger;

    public AccessControllerV2(IRolePermissionService roleService, ILogger<AccessControllerV2> logger)
    {
        _roleService = roleService;
        _logger = logger;
    }

    // ==================== Role Management ====================

    /// <summary>
    /// Get all roles in the company with their permissions.
    /// </summary>
    /// <response code="200">List of roles with their permissions.</response>
    /// <response code="403">User lacks roles.manage permission.</response>
    /// <response code="500">Server error retrieving roles.</response>
    [HttpGet("roles")]
    [HasPermission(Permissions.RolesManage)]
    [ProducesResponseType(typeof(StatusMessage<List<Role>>), 200)]
    public async Task<IActionResult> GetRoles(
        [FromQuery] bool activeOnly = true,
        CancellationToken ct = default)
    {
        try
        {
            var roles = await _roleService.GetCompanyRolesAsync(User, activeOnly, ct);
            return Ok(new StatusMessage<List<Role>>
            {
                Status = "Success",
                Code = "200",
                Message = $"{roles.Count} roles retrieved.",
                Data = roles.ToList()
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve roles.");
            return StatusCode(500, new StatusMessage<object>
            {
                Status = "Failed",
                Code = "500",
                Message = "Failed to retrieve roles.",
                Data = null
            });
        }
    }

    /// <summary>
    /// Get a specific role with all its permissions.
    /// </summary>
    /// <param name="roleId">Role identifier.</param>
    /// <response code="200">Role details with permissions.</response>
    /// <response code="403">User lacks roles.manage permission.</response>
    /// <response code="404">Role not found.</response>
    /// <response code="500">Server error retrieving role.</response>
    [HttpGet("roles/{roleId}")]
    [HasPermission(Permissions.RolesManage)]
    [ProducesResponseType(typeof(StatusMessage<Role>), 200)]
    public async Task<IActionResult> GetRole(
        string roleId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(roleId))
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = "Role ID cannot be empty.",
                Data = null
            });

        try
        {
            var role = await _roleService.GetRoleAsync(User, roleId, ct);
            if (role == null)
                return NotFound(new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "404",
                    Message = $"Role {roleId} not found.",
                    Data = null
                });

            return Ok(new StatusMessage<Role>
            {
                Status = "Success",
                Code = "200",
                Message = "Role retrieved.",
                Data = role
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve role {RoleId}.", roleId);
            return StatusCode(500, new StatusMessage<object>
            {
                Status = "Failed",
                Code = "500",
                Message = "Failed to retrieve role.",
                Data = null
            });
        }
    }

    /// <summary>
    /// Create a new role with permissions.
    /// </summary>
    /// <param name="request">Role creation details.</param>
    /// <response code="201">Role created successfully.</response>
    /// <response code="400">Invalid request (see message for details).</response>
    /// <response code="403">User lacks roles.manage permission.</response>
    /// <response code="500">Server error creating role.</response>
    [HttpPost("roles")]
    [HasPermission(Permissions.RolesManage)]
    [ProducesResponseType(typeof(StatusMessage<string>), 201)]
    public async Task<IActionResult> CreateRole(
        [FromBody] SaveRoleRequest request,
        CancellationToken ct = default)
    {
        if (request == null)
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = "Request body is required.",
                Data = null
            });

        if (!ModelState.IsValid)
        {
            var errors = ModelState.Values.SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .ToList();
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = "Validation error: " + string.Join(", ", errors),
                Data = null
            });
        }

        try
        {
            var perms = request.Permissions?
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList() ?? new List<string>();

            // Validate permissions against catalog
            var knownPerms = Permissions.Catalog.Select(p => p.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var unknownPerm = perms.FirstOrDefault(p => !knownPerms.Contains(p));

            if (unknownPerm != null)
                return BadRequest(new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "400",
                    Message = $"Unknown permission: {unknownPerm}",
                    Data = null
                });

            var roleId = await _roleService.CreateRoleAsync(
                User, request.RoleName.Trim(), request.Description, perms, request.HierarchyLevel, ct);

            return CreatedAtAction(nameof(GetRole), new { roleId }, new StatusMessage<string>
            {
                Status = "Success",
                Code = "201",
                Message = $"Role created with ID {roleId}.",
                Data = roleId
            });
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Validation error creating role.");
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = ex.Message,
                Data = null
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create role.");
            return StatusCode(500, new StatusMessage<object>
            {
                Status = "Failed",
                Code = "500",
                Message = "Failed to create role.",
                Data = null
            });
        }
    }

    /// <summary>
    /// Update a role's permissions (replaces all existing permissions).
    /// </summary>
    /// <param name="roleId">Role identifier.</param>
    /// <param name="request">New list of permission keys.</param>
    /// <response code="200">Role permissions updated.</response>
    /// <response code="400">Invalid request (see message for details).</response>
    /// <response code="403">User lacks roles.manage permission.</response>
    /// <response code="404">Role not found.</response>
    /// <response code="500">Server error updating role permissions.</response>
    [HttpPut("roles/{roleId}/permissions")]
    [HasPermission(Permissions.RolesManage)]
    [ProducesResponseType(typeof(StatusMessage<object>), 200)]
    public async Task<IActionResult> UpdateRolePermissions(
        string roleId,
        [FromBody] UpdateRolePermissionsRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(roleId))
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = "Role ID cannot be empty.",
                Data = null
            });

        if (request == null)
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = "Request body is required.",
                Data = null
            });

        if (!ModelState.IsValid)
        {
            var errors = ModelState.Values.SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .ToList();
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = "Validation error: " + string.Join(", ", errors),
                Data = null
            });
        }

        try
        {
            var perms = request.Permissions?
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList() ?? new List<string>();

            // Validate permissions against catalog
            var knownPerms = Permissions.Catalog.Select(p => p.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var unknownPerm = perms.FirstOrDefault(p => !knownPerms.Contains(p));

            if (unknownPerm != null)
                return BadRequest(new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "400",
                    Message = $"Unknown permission: {unknownPerm}",
                    Data = null
                });

            var updated = await _roleService.UpdateRolePermissionsAsync(
                User, roleId, perms, ct);

            if (!updated)
                return NotFound(new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "404",
                    Message = $"Role {roleId} not found.",
                    Data = null
                });

            return Ok(new StatusMessage<object>
            {
                Status = "Success",
                Code = "200",
                Message = $"Role {roleId} permissions updated. {perms.Count} permission(s) assigned.",
                Data = null
            });
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Validation error updating role permissions.");
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = ex.Message,
                Data = null
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update role {RoleId} permissions.", roleId);
            return StatusCode(500, new StatusMessage<object>
            {
                Status = "Failed",
                Code = "500",
                Message = "Failed to update role permissions.",
                Data = null
            });
        }
    }

    /// <summary>
    /// Create the default roles (Admin, HR, Line Manager, ...) that the company does not have yet.
    /// </summary>
    [HttpPost("roles/defaults")]
    [HasPermission(Permissions.RolesManage)]
    public async Task<IActionResult> CreateDefaultRoles(CancellationToken ct = default)
    {
        try
        {
            var created = await _roleService.CreateDefaultRolesAsync(User, ct);
            return Ok(new StatusMessage<IReadOnlyList<string>>
            {
                Status = "Success",
                Code = "200",
                Message = $"{created.Count} default role(s) created.",
                Data = created
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = ex.Message,
                Data = null
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create default roles.");
            return StatusCode(500, new StatusMessage<object>
            {
                Status = "Failed",
                Code = "500",
                Message = "Failed to create default roles.",
                Data = null
            });
        }
    }

    /// <summary>Rename a role and replace its permissions.</summary>
    [HttpPut("roles/{roleId}")]
    [HasPermission(Permissions.RolesManage)]
    public Task<IActionResult> UpdateRole(
        string roleId,
        [FromBody] SaveRoleRequest request,
        CancellationToken ct = default)
    {
        var known = Permissions.Catalog.Select(p => p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unknown = request.Permissions.FirstOrDefault(p => !known.Contains(p));
        if (unknown != null)
            return Task.FromResult<IActionResult>(BadRequest(Failure("400", $"Unknown permission: {unknown}")));

        return ChangeRole(
            () => _roleService.UpdateRoleAsync(
                User, roleId, request.RoleName.Trim(), request.Description ?? string.Empty, request.Permissions, request.HierarchyLevel, ct),
            "Role updated.");
    }

    /// <summary>Delete a role and remove it from everyone who has it.</summary>
    [HttpDelete("roles/{roleId}")]
    [HasPermission(Permissions.RolesManage)]
    public Task<IActionResult> DeleteRole(string roleId, CancellationToken ct = default) =>
        ChangeRole(() => _roleService.DeleteRoleAsync(User, roleId, ct), "Role deleted.");

    private async Task<IActionResult> ChangeRole(Func<Task<bool>> change, string message)
    {
        try
        {
            if (!await change())
                return NotFound(Failure("404", "Role not found."));

            return Ok(new StatusMessage<object>
            {
                Status = "Success",
                Code = "200",
                Message = message,
                Data = null
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(Failure("400", ex.Message));
        }
    }

    private static StatusMessage<object> Failure(string code, string message) =>
        new() { Status = "Failed", Code = code, Message = message, Data = null };

    /// <summary>Latest changes to users, roles and permissions in the company.</summary>
    [HttpGet("activity")]
    [HasPermission(Permissions.RolesManage)]
    public async Task<IActionResult> Activity(
        [FromServices] IAuditLogRepository auditLogs,
        CancellationToken ct = default)
    {
        var companyId = User.FindFirst("companyId")?.Value ?? string.Empty;
        var entries = await auditLogs.GetRecentAsync(companyId, 200, ct);

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = "Activity retrieved.",
            Data = entries.Select(e => new
            {
                e.Id,
                e.TimestampUtc, // server local time, as elsewhere in AuditTrail
                e.ActorId,
                e.Action,
                e.ResourceId,
                e.NewState
            })
        });
    }

    // ==================== Employee Role Assignment ====================

    /// <summary>
    /// Get roles assigned to an employee.
    /// </summary>
    /// <param name="employeeId">Employee identifier (username).</param>
    /// <response code="200">List of roles assigned to the employee.</response>
    /// <response code="400">Employee ID is empty.</response>
    /// <response code="403">User lacks roles.manage permission.</response>
    /// <response code="500">Server error retrieving employee roles.</response>
    [HttpGet("employees/{employeeId}/roles")]
    [HasPermission(Permissions.RolesManage)]
    [ProducesResponseType(typeof(StatusMessage<List<Role>>), 200)]
    public async Task<IActionResult> GetEmployeeRoles(
        string employeeId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(employeeId))
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = "Employee ID cannot be empty.",
                Data = null
            });

        try
        {
            var roles = await _roleService.GetEmployeeRolesAsync(User, employeeId, ct);
            return Ok(new StatusMessage<List<Role>>
            {
                Status = "Success",
                Code = "200",
                Message = $"{roles.Count} role(s) assigned to employee {employeeId}.",
                Data = roles.OrderBy(r => r.RoleName).ToList()
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve roles for employee {EmployeeId}.", employeeId);
            return StatusCode(500, new StatusMessage<object>
            {
                Status = "Failed",
                Code = "500",
                Message = "Failed to retrieve employee roles.",
                Data = null
            });
        }
    }

    /// <summary>
    /// Get employee's effective permissions (union of all assigned roles' permissions).
    /// </summary>
    /// <param name="employeeId">Employee identifier (username).</param>
    /// <response code="200">List of permission keys employee has.</response>
    /// <response code="400">Employee ID is empty.</response>
    /// <response code="403">User lacks roles.manage permission.</response>
    /// <response code="500">Server error retrieving employee permissions.</response>
    [HttpGet("employees/{employeeId}/permissions")]
    [HasPermission(Permissions.RolesManage)]
    [ProducesResponseType(typeof(StatusMessage<List<string>>), 200)]
    public async Task<IActionResult> GetEmployeeEffectivePermissions(
        string employeeId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(employeeId))
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = "Employee ID cannot be empty.",
                Data = null
            });

        try
        {
            var perms = await _roleService.GetEmployeeEffectivePermissionsAsync(User, employeeId, ct);
            return Ok(new StatusMessage<List<string>>
            {
                Status = "Success",
                Code = "200",
                Message = $"{perms.Count} permission(s) for employee {employeeId}.",
                Data = perms.OrderBy(p => p).ToList()
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve permissions for employee {EmployeeId}.", employeeId);
            return StatusCode(500, new StatusMessage<object>
            {
                Status = "Failed",
                Code = "500",
                Message = "Failed to retrieve employee permissions.",
                Data = null
            });
        }
    }

    /// <summary>
    /// Assign roles to an employee (replaces all existing role assignments).
    /// An empty role list removes all roles, giving the employee no permissions.
    /// </summary>
    /// <param name="employeeId">Employee identifier (username).</param>
    /// <param name="request">New list of role IDs to assign.</param>
    /// <response code="200">Role assignment updated.</response>
    /// <response code="400">Invalid request (see message for details).</response>
    /// <response code="403">User lacks roles.manage permission.</response>
    /// <response code="404">Employee or role not found.</response>
    /// <response code="500">Server error assigning roles.</response>
    [HttpPut("employees/{employeeId}/roles")]
    [HasPermission(Permissions.RolesManage)]
    [ProducesResponseType(typeof(StatusMessage<object>), 200)]
    public async Task<IActionResult> AssignEmployeeRoles(
        string employeeId,
        [FromBody] AssignEmployeeRolesRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(employeeId))
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = "Employee ID cannot be empty.",
                Data = null
            });

        if (request == null)
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = "Request body is required.",
                Data = null
            });

        if (!ModelState.IsValid)
        {
            var errors = ModelState.Values.SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .ToList();
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = "Validation error: " + string.Join(", ", errors),
                Data = null
            });
        }

        try
        {
            var roleIds = request.RoleIds?
                .Where(r => !string.IsNullOrWhiteSpace(r))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList() ?? new List<string>();

            await _roleService.AssignEmployeeRolesAsync(User, employeeId, roleIds, ct);

            return Ok(new StatusMessage<object>
            {
                Status = "Success",
                Code = "200",
                Message = $"Employee {employeeId} assigned to {roleIds.Count} role(s).",
                Data = null
            });
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Validation error assigning roles to employee {EmployeeId}.", employeeId);
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = ex.Message,
                Data = null
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to assign roles to employee {EmployeeId}.", employeeId);
            return StatusCode(500, new StatusMessage<object>
            {
                Status = "Failed",
                Code = "500",
                Message = "Failed to assign roles to employee.",
                Data = null
            });
        }
    }
}
