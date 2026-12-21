using AttendanceBioApi.Common.Responses;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Auth;
using AttendanceBioAPI.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceBioApi.Controllers;

[ApiController]
[Route("api/employee-statuses")]
[Authorize]
public class EmployeeStatusController : ControllerBase
{
    private readonly IEmployeeStatusService _service;
    private readonly ICurrentUserService _currentUserService;

    public EmployeeStatusController(
        IEmployeeStatusService service,
        ICurrentUserService currentUserService)
    {
        _service = service;
        _currentUserService = currentUserService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] ListFilterRequest request,
        CancellationToken cancellationToken)
    {
        var loggedInUser =
            _currentUserService.GetCurrentUser();

        var data = await _service.GetAllAsync(
            request,
            loggedInUser,
            cancellationToken);

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = "Employee Statuses retrieved successfully.",
            Data = data
        });
    }
}