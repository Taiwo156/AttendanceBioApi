using AttendanceBioApi.Common.Responses;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/departments")]
[Authorize]
public class DepartmentsController : ControllerBase
{
    private readonly IDepartmentService _service;

    public DepartmentsController(IDepartmentService service)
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
            Message = "Departments retrieved successfully.",
            Data = data
        });
    }
}