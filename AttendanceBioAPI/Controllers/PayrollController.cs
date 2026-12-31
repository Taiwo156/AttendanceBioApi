using AttendanceBioApi.Common.Responses;
using AttendanceBioApi.Security;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Payroll;
using AttendanceBioAPI.Service.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceBioApi.Controllers;

[ApiController]
[Route("api/payroll")]
[Authorize]
[HasPermission(Permissions.PayrollView, Permissions.PayrollManage, Permissions.PayrollConfigure)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class PayrollController : ControllerBase
{
    private readonly ISalaryService _service;

    public PayrollController(ISalaryService service) => _service = service;

    [HttpGet("rules")]
    public async Task<IActionResult> GetRules() => Success(await _service.GetRulesAsync());

    [HttpGet("rules/defaults")]
    public IActionResult Defaults() => Success(PayrollRules.Nigeria2026());

    [HttpPut("rules"), HasPermission(Permissions.PayrollConfigure)]
    public Task<IActionResult> SaveRules([FromBody] PayrollRules rules) => Try(() => _service.SaveRulesAsync(rules));

    [HttpGet("components")]
    public async Task<IActionResult> GetComponents() => Success(await _service.GetComponentsAsync());

    [HttpPost("components"), HasPermission(Permissions.PayrollConfigure)]
    public Task<IActionResult> AddComponent([FromBody] NewComponent component) =>
        Try(() => _service.AddComponentAsync(component));

    [HttpGet("salaries")]
    public async Task<IActionResult> GetSalaries() => Success(await _service.GetSalariesAsync());

    // The employee id travels in the query string because ids can contain slashes.
    [HttpGet("salary")]
    public async Task<IActionResult> GetSalary([FromQuery] string employeeId)
    {
        var salary = await _service.GetSalaryAsync(employeeId);
        return salary is null ? Failure(404, "Employee not found.") : Success(salary);
    }

    [HttpPut("salary"), HasPermission(Permissions.PayrollManage)]
    public async Task<IActionResult> SaveSalary([FromQuery] string employeeId, [FromBody] SalaryInput input)
    {
        try
        {
            var outcome = await _service.SaveSalaryAsync(employeeId, input);
            return outcome == SaveOutcome.NotFound
                ? Failure(404, "Employee not found.")
                : Success(new { submitted = true });
        }
        catch (ArgumentException ex)
        {
            return Failure(400, ex.Message);
        }
    }

    [HttpPost("preview")]
    public async Task<IActionResult> Preview([FromBody] SalaryInput input)
    {
        try { return Success(await _service.PreviewAsync(input)); }
        catch (ArgumentException ex) { return Failure(400, ex.Message); }
    }

    [HttpPost("solve")]
    public async Task<IActionResult> Solve([FromBody] NetTargetInput input)
    {
        try { return Success(await _service.SolveForNetAsync(input)); }
        catch (ArgumentException ex) { return Failure(400, ex.Message); }
    }

    [HttpGet("structures")]
    public async Task<IActionResult> GetStructures() => Success(await _service.GetStructuresAsync());

    [HttpPost("structures"), HasPermission(Permissions.PayrollConfigure)]
    public Task<IActionResult> AddStructure([FromBody] StructureInput input) =>
        Try(() => _service.SaveStructureAsync(null, input));

    [HttpPut("structures/{id}"), HasPermission(Permissions.PayrollConfigure)]
    public Task<IActionResult> UpdateStructure(string id, [FromBody] StructureInput input) =>
        Try(() => _service.SaveStructureAsync(id, input));

    [HttpDelete("structures/{id}"), HasPermission(Permissions.PayrollConfigure)]
    public Task<IActionResult> DeleteStructure(string id) => Try(() => _service.DeleteStructureAsync(id));

    private async Task<IActionResult> Try(Func<Task> action)
    {
        try
        {
            await action();
            return Success(null);
        }
        catch (ArgumentException ex)
        {
            return Failure(400, ex.Message);
        }
    }

    private IActionResult Success(object? data) =>
        Ok(new StatusMessage<object> { Status = "Success", Code = "200", Message = "OK", Data = data });

    private IActionResult Failure(int code, string message) =>
        StatusCode(code, new StatusMessage<object> { Status = "Failed", Code = code.ToString(), Message = message });
}
