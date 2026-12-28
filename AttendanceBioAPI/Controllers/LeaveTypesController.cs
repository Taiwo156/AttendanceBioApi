using AttendanceBioAPI.Service.Security;
using AttendanceBioApi.Security;
using AttendanceBioApi.Common.Responses;
using AttendanceBioApi.Models.Requests;
using AttendanceBioAPI.Data.Models.Request;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceBioApi.Controllers;

[ApiController]
[Route("api/leave-types")]
[Authorize]
public class LeaveTypesController : ControllerBase
{
    private readonly ILeaveTypeService _service;

    public LeaveTypesController(ILeaveTypeService service)
    {
        _service = service;
    }

    [HttpGet]
    [HasPermission(Permissions.LeaveView, Permissions.LeaveSelf)]
    public async Task<IActionResult> GetAll(
        [FromQuery] ListFilterRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _service.GetAllAsync(request, cancellationToken);

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = "Leave types retrieved successfully.",
            Data = result.Items,
            Total = result.Total,
            Page = result.Page,
            Limit = result.Limit
        });
    }

    [HttpGet("{leaveTypeId}")]
    [HasPermission(Permissions.LeaveView, Permissions.LeaveSelf)]
    public async Task<IActionResult> GetById(string leaveTypeId)
    {
        var leaveType = await _service.GetByIdAsync(leaveTypeId);

        if (leaveType is null)
            return NotFound(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "404",
                Message = "Leave type not found.",
                Data = null
            });

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = "Leave type retrieved successfully.",
            Data = leaveType
        });
    }

    [HttpPost]
    [HasPermission(Permissions.LeaveManage)]
    public async Task<IActionResult> Create([FromBody] CreateLeaveTypeRequest request)
    {
        var result = await _service.CreateAsync(request);

        if (!result.Success)
            return Conflict(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "409",
                Message = result.Message,
                Data = null
            });

        return StatusCode(StatusCodes.Status201Created, new StatusMessage<object>
        {
            Status = "Success",
            Code = "201",
            Message = result.Message,
            Data = null
        });
    }

    [HttpPut("{leaveTypeId}")]
    [HasPermission(Permissions.LeaveManage)]
    public async Task<IActionResult> Update(
        string leaveTypeId,
        [FromBody] UpdateLeaveTypeRequest request)
    {
        var result = await _service.UpdateAsync(leaveTypeId, request);

        if (!result.Success)
            return NotFound(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "404",
                Message = result.Message,
                Data = null
            });

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = result.Message,
            Data = null
        });
    }

    [HttpDelete("{leaveTypeId}")]
    [HasPermission(Permissions.LeaveManage)]
    public async Task<IActionResult> Delete(string leaveTypeId)
    {
        var result = await _service.DeleteAsync(leaveTypeId);

        if (!result.Success)
            return NotFound(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "404",
                Message = result.Message,
                Data = null
            });

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = result.Message,
            Data = null
        });
    }
}