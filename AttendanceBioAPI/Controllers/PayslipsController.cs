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
public class PayslipsController : ControllerBase
{
    private readonly IPayrollReportService _service;

    public PayslipsController(IPayrollReportService service) => _service = service;

    // The two "my" routes only ever return the signed-in user's own pay.
    [HttpGet("api/payslips")]
    public async Task<IActionResult> Mine() =>
        Ok(new StatusMessage<object> { Status = "Success", Code = "200", Message = "OK", Data = await _service.GetMyPayslipsAsync() });

    [HttpGet("api/payslips/{runId:int}/pdf")]
    public async Task<IActionResult> MyPdf(int runId) => Pdf(await _service.MyPayslipAsync(runId));

    [HttpGet("api/payroll-runs/{runId:int}/payslip"), HasPermission(Permissions.PayrollView, Permissions.PayrollManage)]
    public async Task<IActionResult> EmployeePdf(int runId, [FromQuery] string employeeId) =>
        Pdf(await _service.PayslipAsync(runId, employeeId));

    [HttpGet("api/payroll-runs/{runId:int}/bank-schedule"), HasPermission(Permissions.PayrollManage)]
    public Task<IActionResult> BankSchedule(int runId, [FromQuery] string format = "pdf") =>
        Download(format, f => _service.BankScheduleAsync(runId, f));

    [HttpGet("api/payroll-runs/{runId:int}/schedules/{kind:regex(^(paye|pension|nhf)$)}")]
    [HasPermission(Permissions.PayrollView, Permissions.PayrollManage)]
    public Task<IActionResult> Schedule(int runId, string kind, [FromQuery] string format = "pdf") =>
        Download(format, f => _service.StatutoryScheduleAsync(runId, kind.ToLowerInvariant(), f));

    private async Task<IActionResult> Download(string format, Func<string, Task<ReportFile?>> create)
    {
        format = format.ToLowerInvariant();
        if (format is not ("pdf" or "csv" or "xlsx"))
            return BadRequest(Failed("400", "Choose pdf, csv or xlsx."));

        try
        {
            return Pdf(await create(format));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(Failed("400", ex.Message));
        }
    }

    private static StatusMessage<object> Failed(string code, string message) =>
        new() { Status = "Failed", Code = code, Message = message };

    private IActionResult Pdf(ReportFile? file) => file is null
        ? NotFound(Failed("404", "There is nothing to download yet."))
        : File(file.Content, Path.GetExtension(file.FileName) switch
        {
            ".csv" => "text/csv",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            _ => "application/pdf"
        }, file.FileName);
}
