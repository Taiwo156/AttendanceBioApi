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
    public async Task<IActionResult> GetForEmployee(
        [FromQuery] string employeeId,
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