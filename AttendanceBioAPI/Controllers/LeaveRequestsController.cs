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
[Route("api/leave-requests")]
[Authorize]
public class LeaveRequestsController : ControllerBase
{
    private readonly ILeaveRequestService _service;

    public LeaveRequestsController(ILeaveRequestService service)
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
            Message = "Leave requests retrieved successfully.",
            Data = result.Items,
            Total = result.Total,
            Page = result.Page,
            Limit = result.Limit
        });
    }

    [HttpGet("awaiting-me")]
    public async Task<IActionResult> AwaitingMe()
    {
        var items = await _service.GetAwaitingMeAsync();

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = "Requests awaiting your approval.",
            Data = items,
            Total = items.Count
        });
    }

    [HttpGet("{requestId}/approvals")]
    public async Task<IActionResult> Approvals(string requestId)
    {
        var steps = await _service.GetProgressAsync(requestId);

        if (steps is null)
            return NotFound(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "404",
                Message = "Leave request not found.",
                Data = null
            });

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = "Approval progress retrieved.",
            Data = steps
        });
    }

    [HttpGet("{requestId}")]
    [HasPermission(Permissions.LeaveView, Permissions.LeaveSelf)]
    public async Task<IActionResult> GetById(string requestId)
    {
        var item = await _service.GetByIdAsync(requestId);

        if (item is null)
            return NotFound(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "404",
                Message = "Leave request not found.",
                Data = null
            });

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = "Leave request retrieved successfully.",
            Data = item
        });
    }

    [HttpPost]
    [HasPermission(Permissions.LeaveManage, Permissions.LeaveSelf)]
    public async Task<IActionResult> Create([FromBody] CreateLeaveRequest request)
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
            Data = new { requestId = result.RequestId }
        });
    }

    [HttpPut("{requestId}")]
    [HasPermission(Permissions.LeaveManage, Permissions.LeaveSelf)]
    public async Task<IActionResult> Update(
        string requestId,
        [FromBody] UpdateLeaveRequest request)
    {
        var result = await _service.UpdateAsync(requestId, request);

        if (!result.Success)
            return Conflict(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "409",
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

    [HttpPatch("{requestId}/approve")]
    public async Task<IActionResult> Approve(string requestId)
    {
        var result = await _service.ApproveAsync(requestId);

        if (!result.Success)
            return Conflict(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "409",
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

    [HttpPatch("{requestId}/reject")]
    public async Task<IActionResult> Reject(
        string requestId,
        [FromBody] DecideLeaveRequest request)
    {
        var result = await _service.RejectAsync(requestId, request);

        if (!result.Success)
            return Conflict(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "409",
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

    [HttpPatch("{requestId}/cancel")]
    [HasPermission(Permissions.LeaveManage, Permissions.LeaveSelf)]
    public async Task<IActionResult> Cancel(string requestId)
    {
        var result = await _service.CancelAsync(requestId);

        if (!result.Success)
            return Conflict(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "409",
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

    [HttpDelete("{requestId}")]
    [HasPermission(Permissions.LeaveManage)]
    public async Task<IActionResult> Delete(string requestId)
    {
        var result = await _service.DeleteAsync(requestId);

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