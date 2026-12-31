using AttendanceBioApi.Common.Responses;
using AttendanceBioAPI.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceBioApi.Controllers;

[ApiController]
[Route("api/notifications")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class NotificationsController : ControllerBase
{
    private readonly INotificationService _service;

    public NotificationsController(INotificationService service) => _service = service;

    [HttpGet]
    public async Task<IActionResult> Mine() => Ok(new StatusMessage<object>
    {
        Status = "Success", Code = "200", Message = "OK", Data = await _service.GetMineAsync()
    });
}
