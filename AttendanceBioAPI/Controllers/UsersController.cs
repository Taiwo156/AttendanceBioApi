using AttendanceBioApi.Common.Responses;
using AttendanceBioApi.Security;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceBioApi.Controllers;

[ApiController]
[Route("api/users")]
[Authorize]
[HasPermission(Permissions.UsersManage)]
public class UsersController : ControllerBase
{
    private readonly IUserAccountService _service;

    public UsersController(IUserAccountService service) => _service = service;

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct) =>
        Ok(Success(await _service.ListAsync(ct), "Users retrieved."));

    [HttpPost]
    public Task<IActionResult> Create([FromBody] CreateUserRequest request, CancellationToken ct) =>
        Run(async () =>
        {
            await _service.CreateAsync(request, ct);
            return true;
        }, "User created.");

    [HttpPut("{username}")]
    public Task<IActionResult> Update(string username, [FromBody] SaveUserRequest request, CancellationToken ct) =>
        Run(() => _service.UpdateAsync(username, request, ct), "User updated.");

    [HttpPut("{username}/password")]
    public Task<IActionResult> ResetPassword(string username, [FromBody] ResetPasswordRequest request, CancellationToken ct) =>
        Run(() => _service.ResetPasswordAsync(username, request.Password, ct), "Password reset.");

    private async Task<IActionResult> Run(Func<Task<bool>> action, string message)
    {
        try
        {
            return await action()
                ? Ok(Success<object?>(null, message))
                : NotFound(Failure("404", "User not found."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(Failure("400", ex.Message));
        }
    }

    private static StatusMessage<T> Success<T>(T data, string message) =>
        new() { Status = "Success", Code = "200", Message = message, Data = data };

    private static StatusMessage<object> Failure(string code, string message) =>
        new() { Status = "Failed", Code = code, Message = message, Data = null };
}
