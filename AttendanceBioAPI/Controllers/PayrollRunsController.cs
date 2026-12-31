using AttendanceBioApi.Common.Responses;
using AttendanceBioApi.Security;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceBioApi.Controllers;

public sealed record NewRun(string Month);

// Reading one run, approving and rejecting are open to any signed-in user because an approver
// may hold no payroll permission; the service checks who they are.
[ApiController]
[Route("api/payroll-runs")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class PayrollRunsController : ControllerBase
{
    private readonly IPayrollRunService _service;

    public PayrollRunsController(IPayrollRunService service) => _service = service;

    [HttpGet, HasPermission(Permissions.PayrollView, Permissions.PayrollManage)]
    public async Task<IActionResult> List() => Reply(await _service.GetRunsAsync());

    [HttpGet("awaiting-me")]
    public async Task<IActionResult> AwaitingMe() => Reply(await _service.GetAwaitingMeAsync());

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id)
    {
        var run = await _service.GetRunAsync(id);
        return run is null
            ? NotFound(new StatusMessage<object> { Status = "Failed", Code = "404", Message = "Payroll run not found." })
            : Reply(run);
    }

    [HttpPost, HasPermission(Permissions.PayrollManage)]
    public async Task<IActionResult> Create([FromBody] NewRun request)
    {
        try { return Reply(new { id = await _service.CreateAsync(request.Month) }); }
        catch (ArgumentException ex) { return Refused(ex); }
    }

    [HttpPost("{id:int}/calculate"), HasPermission(Permissions.PayrollManage)]
    public Task<IActionResult> Calculate(int id) => Try(() => _service.CalculateAsync(id), "Recalculated.");

    [HttpPost("{id:int}/adjustments"), HasPermission(Permissions.PayrollManage)]
    public Task<IActionResult> Add(int id, [FromBody] AdjustmentInput input) =>
        Try(() => _service.AddAdjustmentAsync(id, input), "Added.");

    [HttpDelete("{id:int}/adjustments/{adjustmentId:int}"), HasPermission(Permissions.PayrollManage)]
    public Task<IActionResult> Remove(int id, int adjustmentId) =>
        Try(() => _service.RemoveAdjustmentAsync(id, adjustmentId), "Removed.");

    [HttpDelete("{id:int}"), HasPermission(Permissions.PayrollManage)]
    public Task<IActionResult> Delete(int id) => Try(() => _service.DeleteAsync(id), "Draft deleted.");

    [HttpPost("{id:int}/submit"), HasPermission(Permissions.PayrollManage)]
    public Task<IActionResult> Submit(int id) => Try(() => _service.SubmitAsync(id), "Sent for approval.");

    [HttpPost("{id:int}/withdraw"), HasPermission(Permissions.PayrollManage)]
    public Task<IActionResult> Withdraw(int id) => Try(() => _service.WithdrawAsync(id), "Back in draft.");

    [HttpPost("{id:int}/approve")]
    public Task<IActionResult> Approve(int id, [FromBody] SalaryDecision decision) => Decide(id, true, decision.Comment);

    [HttpPost("{id:int}/reject")]
    public Task<IActionResult> Reject(int id, [FromBody] SalaryDecision decision) => Decide(id, false, decision.Comment);

    private async Task<IActionResult> Decide(int id, bool approve, string? comment)
    {
        try { return Reply(null, await _service.DecideAsync(id, approve, comment)); }
        catch (ArgumentException ex) { return Refused(ex); }
    }

    private async Task<IActionResult> Try(Func<Task> action, string done)
    {
        try
        {
            await action();
            return Reply(null, done);
        }
        catch (ArgumentException ex) { return Refused(ex); }
    }

    private IActionResult Refused(ArgumentException ex) =>
        BadRequest(new StatusMessage<object> { Status = "Failed", Code = "400", Message = ex.Message });

    private IActionResult Reply(object? data, string message = "OK") =>
        Ok(new StatusMessage<object> { Status = "Success", Code = "200", Message = message, Data = data });
}
