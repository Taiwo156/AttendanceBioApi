using AttendanceBioAPI.Service.Security;
using AttendanceBioApi.Security;
using AttendanceBioApi.Common.Responses;
using AttendanceBioApi.Models.Requests;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceBioApi.Controllers;

[ApiController]
[Route("api/leave-balances")]
[Authorize]
public class LeaveBalancesController : ControllerBase
{
    private readonly ILeaveBalanceService _service;

    public LeaveBalancesController(ILeaveBalanceService service)
    {
        _service = service;
    }

    [HttpGet("report")]
    [HasPermission(Permissions.LeaveView)]
    public async Task<IActionResult> GetReport(
        [FromQuery] ListFilterRequest request,
        [FromQuery] int year,
        CancellationToken cancellationToken)
    {
        if (year <= 0) year = DateTime.UtcNow.Year;

        var result = await _service.GetReportAsync(request, year, cancellationToken);

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = "Leave balances retrieved successfully.",
            Data = result.Items,
            Total = result.Total,
            Page = result.Page,
            Limit = result.Limit
        });
    }

    [HttpGet]
    [HasPermission(Permissions.LeaveView, Permissions.LeaveSelf)]
    public async Task<IActionResult> GetForEmployee(
        [FromQuery] string employeeId,
        [FromServices] IPermissionService permissions,
        [FromQuery] int year,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(employeeId))
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = "employeeId is required.",
                Data = null
            });

        var isOwn = string.Equals(employeeId, User.FindFirst("username")?.Value, StringComparison.OrdinalIgnoreCase);
        if (!isOwn)
        {
            var granted = await permissions.GetUserPermissionsAsync(User, cancellationToken);
            if (!granted.Contains(Permissions.All) && !granted.Contains(Permissions.LeaveView))
                return Forbid();
        }

        if (year <= 0) year = DateTime.UtcNow.Year;

        var balances = await _service.GetForEmployeeAsync(employeeId, year, cancellationToken);

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = "Leave balances retrieved successfully.",
            Data = balances
        });
    }
}