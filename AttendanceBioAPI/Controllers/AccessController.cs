using AttendanceBioApi.Common.Responses;
using AttendanceBioApi.Security;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Security;
using AttendanceBioApi.Data.Models.Requests;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceBioApi.Controllers;

[ApiController]
[Route("api/access")]
[Authorize]
public class AccessController : ControllerBase
{
    private readonly IPermissionService _permissions;
    private readonly ILogger<AccessController> _logger;

    public AccessController(IPermissionService permissions, ILogger<AccessController> logger)
    {
        _permissions = permissions;
        _logger = logger;
    }

    [HttpGet("my-permissions")]
    public async Task<IActionResult> MyPermissions(CancellationToken ct)
    {
        try
        {
            var granted = await _permissions.GetUserPermissionsAsync(User, ct);
            return Ok(new StatusMessage<IReadOnlyList<string>>
            {
                Status = "Success",
                Code = "200",
                Message = "Permissions retrieved.",
                Data = granted.ToList()
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve permissions for the current user.");
            return StatusCode(500, new StatusMessage<object>
            {
                Status = "Failed",
                Code = "500",
                Message = "Failed to retrieve permissions.",
                Data = null
            });
        }
    }

    [HttpGet("catalog")]
    [HasPermission(Permissions.RolesManage)]
    public IActionResult Catalog()
    {
        return Ok(new StatusMessage<IReadOnlyList<PermissionInfo>>
        {
            Status = "Success",
            Code = "200",
            Message = "Permission catalog retrieved.",
            Data = Permissions.Catalog
        });
    }

    [HttpGet("users")]
    [HasPermission(Permissions.RolesManage)]
    public async Task<IActionResult> Users(CancellationToken ct)
    {
        try
        {
            var users = await _permissions.GetUsersAsync(User, ct);
            return Ok(new StatusMessage<IReadOnlyList<AccessUserSummary>>
            {
                Status = "Success",
                Code = "200",
                Message = "Users retrieved.",
                Data = users
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve users for access control.");
            return StatusCode(500, new StatusMessage<object>
            {
                Status = "Failed",
                Code = "500",
                Message = "Failed to retrieve users.",
                Data = null
            });
        }
    }

    [HttpPut("users/{employeeId}")]
    [HasPermission(Permissions.RolesManage)]
    public async Task<IActionResult> Save(
        string employeeId,
        [FromBody] SaveAccessRequest request,
        CancellationToken ct)
    {
        try
        {
            // Validate employeeId parameter
            if (string.IsNullOrWhiteSpace(employeeId))
            {
                return BadRequest(new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "400",
                    Message = "Employee ID cannot be empty.",
                    Data = null
                });
            }

            // Validate request object via model state (validation attributes on SaveAccessRequest)
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();

                return BadRequest(new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "400",
                    Message = "Invalid request: " + string.Join(", ", errors),
                    Data = null
                });
            }

            var requested = (request?.Permissions ?? new List<string>())
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (requested.Count == 0)
            {
                return BadRequest(new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "400",
                    Message = "At least one permission must be specified.",
                    Data = null
                });
            }

            var known = Permissions.Catalog.Select(p => p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var unknown = requested.FirstOrDefault(p => !known.Contains(p));

            if (unknown is not null)
            {
                return BadRequest(new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "400",
                    Message = $"Unknown permission: {unknown}",
                    Data = null
                });
            }

            var currentEmployeeId = await _permissions.GetEmployeeIdAsync(User, ct);

            // Validate that actor has valid identity
            if (string.IsNullOrWhiteSpace(currentEmployeeId))
            {
                _logger.LogWarning("Attempted permission change by user with no employee ID.");
                return Unauthorized(new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "401",
                    Message = "User identity not properly established.",
                    Data = null
                });
            }

            var isSelf = string.Equals(currentEmployeeId, employeeId, StringComparison.OrdinalIgnoreCase);

            // Prevent privilege escalation: cannot remove own access control permission
            if (isSelf && !requested.Contains(Permissions.RolesManage, StringComparer.OrdinalIgnoreCase))
            {
                _logger.LogWarning("User {UserId} attempted to remove their own access control permission.", currentEmployeeId);
                return BadRequest(new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "400",
                    Message = "You cannot remove your own access control permission.",
                    Data = null
                });
            }

            var saved = await _permissions.SaveUserAsync(User, employeeId, requested, ct);

            if (!saved)
            {
                return NotFound(new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "404",
                    Message = "Employee not found in your scope.",
                    Data = null
                });
            }

            _logger.LogInformation("Permission changes saved for employee {EmployeeId} by user {ActorId}.", 
                employeeId, currentEmployeeId);

            return Ok(new StatusMessage<object>
            {
                Status = "Success",
                Code = "200",
                Message = "Access updated. Changes apply within a minute.",
                Data = employeeId
            });
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Validation error while saving access for {EmployeeId}.", employeeId);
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
            _logger.LogError(ex, "Failed to save access for employee {EmployeeId}.", employeeId);
            return StatusCode(500, new StatusMessage<object>
            {
                Status = "Failed",
                Code = "500",
                Message = "Failed to save access.",
                Data = null
            });
        }
    }
}