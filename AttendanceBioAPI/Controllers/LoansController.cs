using AttendanceBioApi.Common.Responses;
using AttendanceBioApi.Security;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceBioApi.Controllers;

public sealed record PauseLoanRequest(string Month);
public sealed record PayOffLoanRequest(string Note);

[ApiController]
[Route("api/loans")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class LoansController : ControllerBase
{
    private readonly ILoanService _service;

    public LoansController(ILoanService service) => _service = service;

    [HttpGet("types")]
    [HasPermission(Permissions.LoansView, Permissions.LoansRequest, Permissions.LoansManage, Permissions.LoansApprove,
        Permissions.PayrollConfigure)]
    public async Task<IActionResult> Types() => Reply(await _service.GetTypesAsync(), "OK");

    [HttpPost("types"), HasPermission(Permissions.PayrollConfigure)]
    public Task<IActionResult> AddType([FromBody] LoanType type)
    {
        type.Id = 0;
        return Try(async () =>
        {
            await _service.SaveTypeAsync(type);
            return "Loan type saved.";
        });
    }

    [HttpPut("types/{id:int}"), HasPermission(Permissions.PayrollConfigure)]
    public Task<IActionResult> EditType(int id, [FromBody] LoanType type)
    {
        type.Id = id;
        return Try(async () =>
        {
            await _service.SaveTypeAsync(type);
            return "Loan type saved.";
        });
    }

    [HttpGet("options"), HasPermission(Permissions.LoansRequest, Permissions.LoansManage)]
    public async Task<IActionResult> Options() => Reply(await _service.GetOptionsAsync(), "OK");

    [HttpPost("preview"), HasPermission(Permissions.LoansRequest, Permissions.LoansManage)]
    public Task<IActionResult> Preview([FromBody] LoanInput input) =>
        TryData(async () => await _service.PreviewAsync(input));

    [HttpPost, HasPermission(Permissions.LoansRequest, Permissions.LoansManage)]
    public Task<IActionResult> Create([FromBody] LoanInput input) =>
        TryData(async () => new { id = await _service.RequestAsync(input) });

    [HttpGet]
    [HasPermission(Permissions.LoansView, Permissions.LoansRequest, Permissions.LoansManage, Permissions.LoansApprove)]
    public async Task<IActionResult> List() => Reply(await _service.GetLoansAsync(), "OK");

    // The service decides who may see and act on each loan.
    [HttpGet("awaiting-me")]
    public async Task<IActionResult> AwaitingMe() => Reply(await _service.GetAwaitingMeAsync(), "OK");

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id)
    {
        var loan = await _service.GetLoanAsync(id);
        return loan is null
            ? NotFound(new StatusMessage<object> { Status = "Failed", Code = "404", Message = "Loan not found." })
            : Reply(loan, "OK");
    }

    [HttpPost("{id:int}/approve"), HasPermission(Permissions.LoansApprove)]
    public Task<IActionResult> Approve(int id, [FromBody] SalaryDecision decision) =>
        Try(() => _service.DecideAsync(id, true, decision.Comment));

    [HttpPost("{id:int}/reject"), HasPermission(Permissions.LoansApprove)]
    public Task<IActionResult> Reject(int id, [FromBody] SalaryDecision decision) =>
        Try(() => _service.DecideAsync(id, false, decision.Comment));

    [HttpDelete("{id:int}")]
    public Task<IActionResult> Withdraw(int id) => Try(async () =>
    {
        await _service.WithdrawAsync(id);
        return "The request was withdrawn.";
    });

    [HttpPost("{id:int}/pause"), HasPermission(Permissions.LoansManage)]
    public Task<IActionResult> Pause(int id, [FromBody] PauseLoanRequest request) => Try(async () =>
    {
        await _service.PauseAsync(id, request.Month);
        return "Paused. The schedule moved by one month.";
    });

    [HttpPost("{id:int}/payoff"), HasPermission(Permissions.LoansApprove)]
    public Task<IActionResult> PayOff(int id, [FromBody] PayOffLoanRequest request) => Try(async () =>
    {
        await _service.PayOffAsync(id, request.Note);
        return "The loan is paid off.";
    });

    [HttpGet("report"), HasPermission(Permissions.LoansView, Permissions.LoansManage, Permissions.LoansApprove)]
    public async Task<IActionResult> Report([FromQuery] string format = "pdf")
    {
        format = format.ToLowerInvariant();
        if (format is not ("pdf" or "csv" or "xlsx"))
            return Refused("Choose pdf, csv or xlsx.");

        try
        {
            var file = await _service.ReportAsync(format);
            return File(file.Content, format switch
            {
                "csv" => "text/csv",
                "xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                _ => "application/pdf"
            }, file.FileName);
        }
        catch (ArgumentException ex)
        {
            return Refused(ex.Message);
        }
    }

    private async Task<IActionResult> Try(Func<Task<string>> action)
    {
        try
        {
            return Reply(null, await action());
        }
        catch (ArgumentException ex)
        {
            return Refused(ex.Message);
        }
    }

    private async Task<IActionResult> TryData(Func<Task<object>> action)
    {
        try
        {
            return Reply(await action(), "OK");
        }
        catch (ArgumentException ex)
        {
            return Refused(ex.Message);
        }
    }

    private IActionResult Reply(object? data, string message) =>
        Ok(new StatusMessage<object> { Status = "Success", Code = "200", Message = message, Data = data });

    private IActionResult Refused(string message) =>
        BadRequest(new StatusMessage<object> { Status = "Failed", Code = "400", Message = message });
}
