using AttendanceBioApi.Common.Responses;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceBioApi.Controllers;

[ApiController]
[Route("api/employee-types")]
[Authorize]
public class EmployeeTypesController : ControllerBase
{
    private readonly IEmployeeTypeService _service;

    public EmployeeTypesController(IEmployeeTypeService service)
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
            Message = "Employee types retrieved successfully.",
            Data = data
        });
    }
}