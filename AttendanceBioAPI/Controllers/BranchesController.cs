using AttendanceBioApi.Common.Responses;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/company-branches")]
[Authorize]
public class BranchesController : ControllerBase
{
    private readonly ICompanyBranchService _service;

    public BranchesController(ICompanyBranchService service)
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
            Message = "Company Branches retrieved successfully.",
            Data = data
        });
    }
}