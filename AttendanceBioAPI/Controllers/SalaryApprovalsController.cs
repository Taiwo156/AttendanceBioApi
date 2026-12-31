using AttendanceBioApi.Common.Responses;
using AttendanceBioAPI.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceBioApi.Controllers;

public sealed record SalaryDecision(string? Comment);

// An approver such as the MD need not hold a payroll permission, so the service decides
// who may see and act on each change.
[ApiController]
[Route("api/salary-approvals")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SalaryApprovalsController : ControllerBase
{
    private readonly ISalaryService _service;

    public SalaryApprovalsController(ISalaryService service) => _service = service;

    [HttpGet]
    public async Task<IActionResult> Get() => Reply(await _service.GetPendingChangesAsync(), "OK");

    [HttpPost("{id:int}/approve")]
    public Task<IActionResult> Approve(int id, [FromBody] SalaryDecision decision) =>
        Try(() => _service.DecideChangeAsync(id, true, decision.Comment));

    [HttpPost("{id:int}/reject")]
    public Task<IActionResult> Reject(int id, [FromBody] SalaryDecision decision) =>
        Try(() => _service.DecideChangeAsync(id, false, decision.Comment));

    [HttpDelete("{id:int}")]
    public Task<IActionResult> Cancel(int id) => Try(async () =>
    {
        await _service.CancelChangeAsync(id);
        return "The change was withdrawn.";
    });

    private async Task<IActionResult> Try(Func<Task<string>> action)
    {
        try
        {
            return Reply(null, await action());
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new StatusMessage<object> { Status = "Failed", Code = "400", Message = ex.Message });
        }
    }

    private IActionResult Reply(object? data, string message) =>
        Ok(new StatusMessage<object> { Status = "Success", Code = "200", Message = message, Data = data });
}
