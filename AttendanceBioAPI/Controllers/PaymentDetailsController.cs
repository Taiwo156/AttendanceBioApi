using AttendanceBioApi.Common.Responses;
using AttendanceBioApi.Security;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceBioApi.Controllers;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class PaymentDetailsController : ControllerBase
{
    private readonly IPaymentDetailsService _service;

    public PaymentDetailsController(IPaymentDetailsService service) => _service = service;

    // The employee id travels in the query string because ids can contain slashes.
    [HttpGet("api/payroll/payment-details"), HasPermission(Permissions.PayrollView, Permissions.PayrollManage)]
    public async Task<IActionResult> Get([FromQuery] string employeeId)
    {
        var details = await _service.GetAsync(employeeId);
        return details is null ? Missing() : Reply(details, "OK");
    }

    [HttpPut("api/payroll/payment-details"), HasPermission(Permissions.PayrollManage)]
    public async Task<IActionResult> Save([FromQuery] string employeeId, [FromBody] PaymentDetailsInput input)
    {
        try
        {
            var message = await _service.SaveAsync(employeeId, input);
            return message is null ? Missing() : Reply(null, message);
        }
        catch (ArgumentException ex)
        {
            return Refused(ex);
        }
    }

    // An approver such as the MD need not hold a payroll permission, so the service decides.
    [HttpGet("api/payment-approvals")]
    public async Task<IActionResult> Pending() => Reply(await _service.GetPendingChangesAsync(), "OK");

    [HttpPost("api/payment-approvals/{id:int}/approve")]
    public Task<IActionResult> Approve(int id, [FromBody] SalaryDecision decision) =>
        Try(() => _service.DecideAsync(id, true, decision.Comment));

    [HttpPost("api/payment-approvals/{id:int}/reject")]
    public Task<IActionResult> Reject(int id, [FromBody] SalaryDecision decision) =>
        Try(() => _service.DecideAsync(id, false, decision.Comment));

    [HttpDelete("api/payment-approvals/{id:int}")]
    public Task<IActionResult> Cancel(int id) => Try(async () =>
    {
        await _service.CancelAsync(id);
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
            return Refused(ex);
        }
    }

    private IActionResult Reply(object? data, string message) =>
        Ok(new StatusMessage<object> { Status = "Success", Code = "200", Message = message, Data = data });

    private IActionResult Refused(ArgumentException ex) =>
        BadRequest(new StatusMessage<object> { Status = "Failed", Code = "400", Message = ex.Message });

    private IActionResult Missing() =>
        NotFound(new StatusMessage<object> { Status = "Failed", Code = "404", Message = "Employee not found." });
}
