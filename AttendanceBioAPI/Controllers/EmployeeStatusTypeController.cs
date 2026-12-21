using AttendanceBioApi.Common.Responses;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net.NetworkInformation;

[ApiController]
[Route("api/employee-status-types")]
[Authorize]
public class EmployeeStatusTypeController : ControllerBase
{
    private readonly IEmployeeStatusTypeService _service;

    public EmployeeStatusTypeController(IEmployeeStatusTypeService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] ListFilterRequest request)
    {
        var data = await _service.GetAllAsync();

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = "Employee Status retrieved successfully.",
            Data = data
        });
    }
}