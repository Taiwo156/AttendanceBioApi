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
    private readonly ISalaryService _salaries;

    private readonly IPayrollRunService _payroll;

    public WorkflowsController(IWorkflowService service, ISalaryService salaries, IPayrollRunService payroll)
    {
        _payroll = payroll;
        _service = service;
        _salaries = salaries;
    }

    [HttpGet("payroll")]
    public async Task<IActionResult> GetPayroll() =>
        Ok(Success(await _payroll.GetApprovalStepsAsync(), "Workflow retrieved."));

    [HttpPut("payroll")]
    public async Task<IActionResult> SavePayroll([FromBody] SaveWorkflowRequest request)
    {
        try
        {
            await _payroll.SaveApprovalStepsAsync(request.Steps);
            return Ok(Success(null, "Workflow saved."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new StatusMessage<object> { Status = "Failed", Code = "400", Message = ex.Message });
        }
    }

    [HttpGet("salary")]
    public async Task<IActionResult> GetSalary() =>
        Ok(Success(await _salaries.GetApprovalStepsAsync(), "Workflow retrieved."));

    [HttpPut("salary")]
    public async Task<IActionResult> SaveSalary([FromBody] SaveWorkflowRequest request)
    {
        try
        {
            await _salaries.SaveApprovalStepsAsync(request.Steps);
            return Ok(Success(null, "Workflow saved."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new StatusMessage<object> { Status = "Failed", Code = "400", Message = ex.Message });
        }
    }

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
