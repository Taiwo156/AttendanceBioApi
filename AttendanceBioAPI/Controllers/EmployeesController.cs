using AttendanceBioAPI.Service.Security;
using AttendanceBioApi.Security;
using AttendanceBioApi.Common.Responses;
using AttendanceBioApi.Models.Requests;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.ViewModels.Employees;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceBioApi.Controllers;

[ApiController]
[Route("api/employees")]
[Authorize]
public class EmployeesController : ControllerBase
{
    private readonly IEmployeeService _employeeService;

    public EmployeesController(IEmployeeService employeeService)
    {
        _employeeService = employeeService;
    }

    [HttpGet]
    [HasPermission(Permissions.EmployeesView)]
    public async Task<IActionResult> GetAll(
    [FromQuery] ListFilterRequest request,
    CancellationToken cancellationToken)
    {
        var result = await _employeeService.GetAllAsync(
            request,
            cancellationToken);

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = "Employees retrieved successfully.",
            Data = result.Items,
            Total = result.Total,
            Page = result.Page,
            Limit = result.Limit
        });
    }

    [HttpGet("{employeeId}")]
    [HasPermission(Permissions.EmployeesView)]
    public async Task<IActionResult> GetById(string employeeId)
    {
        var employee = await _employeeService.GetByIdAsync(employeeId);

        if (employee == null)
        {
            return NotFound(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "404",
                Message = "Employee not found.",
                Data = null
            });
        }

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = "Employee retrieved successfully.",
            Data = employee
        });
    }

    [HttpPost]
    [HasPermission(Permissions.EmployeesManage)]
    public async Task<IActionResult> Create(
    [FromBody] CreateEmployeeRequest request)
    {
        var result = await _employeeService.CreateAsync(request);

        if (!result.Success)
        {
            return Conflict(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "409",
                Message = result.Message,
                Data = null
            });
        }

        return StatusCode(
            StatusCodes.Status201Created,
            new StatusMessage<object>
            {
                Status = "Success",
                Code = "201",
                Message = result.Message,
                Data = new
                {
                    employeeId = result.EmployeeId
                }
            });
    }


    [HttpPost("bulk")]
    [HasPermission(Permissions.EmployeesManage)]
    public async Task<ActionResult<StatusMessage<IReadOnlyList<BulkEmployeeCreateResult>>>>
        CreateBulk([FromBody] List<CreateEmployeeRequest> requests)
    {
        if (requests is null || requests.Count == 0)
        {
            return BadRequest(
                new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "400",
                    Message = "At least one employee is required.",
                    Data = null
                });
        }

        try
        {
            var results = await _employeeService.CreateBulkAsync(requests);

            var succeeded = results.Count(x => x.Success);
            var failed = results.Count - succeeded;

            return Ok(
                new StatusMessage<IReadOnlyList<BulkEmployeeCreateResult>>
                {
                    Status = failed == 0 ? "Success" : "PartialSuccess",
                    Code = "200",
                    Message = $"Processed {results.Count} employees. " +
                              $"{succeeded} succeeded, {failed} failed.",
                    Data = results,
                    Total = results.Count
                });
        }
        catch (Exception)
        {
            return StatusCode(
                500,
                new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "500",
                    Message = "Failed to process the employee batch.",
                    Data = null
                });
        }
    }


    [HttpPut("{employeeId}")]
    [HasPermission(Permissions.EmployeesManage)]
    public async Task<IActionResult> Update(
        string employeeId,
        [FromBody] UpdateEmployeeRequest request)
    {
        var result = await _employeeService.UpdateAsync(
            employeeId,
            request);

        if (!result.Success)
        {
            return NotFound(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "404",
                Message = result.Message,
                Data = null
            });
        }

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = result.Message,
            Data = null
        });
    }

    [HttpDelete("{employeeId}")]
    [HasPermission(Permissions.EmployeesManage)]
    public async Task<IActionResult> Delete(string employeeId)
    {
        var result = await _employeeService.DeleteAsync(employeeId);

        if (!result.Success)
        {
            return NotFound(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "404",
                Message = result.Message,
                Data = null
            });
        }

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = result.Message,
            Data = null
        });
    }

    [HttpGet("line-manager-candidates")]
    [HasPermission(Permissions.EmployeesManage)]
    public async Task<IActionResult> GetLineManagerCandidates(
    [FromQuery] string? excludeEmployeeId,
    CancellationToken cancellationToken)
    {
        var candidates = await _employeeService.GetLineManagerCandidatesAsync(
            excludeEmployeeId, cancellationToken);

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = "Line manager candidates retrieved successfully.",
            Data = candidates,
            Total = candidates.Count
        });
    }
}