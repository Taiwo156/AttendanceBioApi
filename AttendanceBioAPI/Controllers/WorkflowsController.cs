using AttendanceBioApi.Common.Responses;
using AttendanceBioApi.Security;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceBioApi.Controllers;

[ApiController]
[Route("api/workflows")]
[Authorize]
[HasPermission(Permissions.SettingsManage)]
public class WorkflowsController : ControllerBase
{
    private readonly IWorkflowService _service;

    public WorkflowsController(IWorkflowService service) => _service = service;

    [HttpGet("leave")]
    public async Task<IActionResult> GetLeave() => Ok(Success(await _service.GetLeaveStepsAsync(), "Workflow retrieved."));

    [HttpPut("leave")]
    public async Task<IActionResult> SaveLeave([FromBody] SaveWorkflowRequest request)
    {
        try
        {
            await _service.SaveLeaveStepsAsync(request.Steps);
            return Ok(Success(null, "Workflow saved."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new StatusMessage<object> { Status = "Failed", Code = "400", Message = ex.Message });
        }
    }

    [HttpGet("approvers")]
    public async Task<IActionResult> Approvers() => Ok(Success(await _service.GetApproverOptionsAsync(), "Approvers retrieved."));

    private static StatusMessage<object> Success(object? data, string message) =>
        new() { Status = "Success", Code = "200", Message = message, Data = data };
}
