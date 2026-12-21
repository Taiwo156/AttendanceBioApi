using AttendanceBioApi.Common.Responses;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/designations")]
[Authorize]
public class DesignationController : ControllerBase
{
    private readonly IDesignationService _service;

    public DesignationController(IDesignationService service)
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
            Message = "Designations retrieved successfully.",
            Data = data
        });
    }
}