using System.Security.Claims;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Security;
using Microsoft.AspNetCore.Http;
using AttendanceBioAPI.Service.Helpers;

namespace AttendanceBioAPI.Service;

public class UserAccountService : IUserAccountService
{
    private const int PasswordColumnLength = 15;

    private readonly IUserRepository _users;
    private readonly ICurrentUserService _current;
    private readonly IPermissionService _permissions;
    private readonly IAuditLogService _auditLog;
    private readonly IHttpContextAccessor _http;

    public UserAccountService(
        IUserRepository users,
        ICurrentUserService current,
        IPermissionService permissions,
        IAuditLogService auditLog,
        IHttpContextAccessor http)
    {
        _users = users;
        _current = current;
        _permissions = permissions;
        _auditLog = auditLog;
        _http = http;
    }

    private ClaimsPrincipal Actor => _http.HttpContext!.User;

    public Task<IReadOnlyList<UserAccount>> ListAsync(CancellationToken ct = default) =>
        _users.ListAccountsAsync(_current.CompanyId, _current.DivisionId, _current.DepartmentId, ct);

    public async Task CreateAsync(CreateUserRequest request, CancellationToken ct = default)
    {
        // A username can already carry roles or be a bootstrap admin.
        await EnsureNotMorePrivilegedAsync(request.Username, ct);

        if (await _users.UsernameExistsAsync(_current.CompanyId, request.Username, ct))
            throw new ArgumentException("That username is already in use.");

        await _users.CreateAccountAsync(
            _current.CompanyId, _current.DivisionId, _current.DepartmentId,
            request, Encode(request.Password), ct);

        await AuditAsync(request.Username, "CreateUser", ct);
    }

    public async Task<bool> UpdateAsync(string username, SaveUserRequest request, CancellationToken ct = default)
    {
        await EnsureNotMorePrivilegedAsync(username, ct);

        if (!request.Active && string.Equals(username, _current.Username, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("You cannot deactivate your own account.");

        var updated = await _users.UpdateAccountAsync(
            _current.CompanyId, _current.DivisionId, _current.DepartmentId, username, request, ct);

        if (updated)
            await AuditAsync(username, request.Active ? "UpdateUser" : "DeactivateUser", ct);

        return updated;
    }

    public async Task<bool> ResetPasswordAsync(string username, string password, CancellationToken ct = default)
    {
        await EnsureNotMorePrivilegedAsync(username, ct);

        var updated = await _users.SetPasswordAsync(
            _current.CompanyId, _current.DivisionId, _current.DepartmentId, username, Encode(password), ct);

        if (updated)
            await AuditAsync(username, "ResetPassword", ct);

        return updated;
    }

    public async Task<string?> CheckEmployeeChangeAsync(
        string employeeId, bool deleting, bool stillActive, CancellationToken ct = default)
    {
        if (!await _users.LoginExistsAsync(
                _current.CompanyId, _current.DivisionId, _current.DepartmentId, employeeId, ct))
            return null;

        var isSelf = string.Equals(employeeId, _current.Username, StringComparison.OrdinalIgnoreCase);
        if (isSelf && (deleting || !stillActive))
            return "You cannot delete or deactivate your own account.";

        if (deleting && !(await _permissions.GetUserPermissionsAsync(Actor, ct))
                .Any(p => p == Permissions.All || p == Permissions.UsersManage))
            return "This employee has a user account. Only someone who manages users can delete them.";

        try
        {
            await EnsureNotMorePrivilegedAsync(employeeId, ct);
            return null;
        }
        catch (ArgumentException ex)
        {
            return ex.Message;
        }
    }

    // Stops someone taking over a more powerful account, e.g. by resetting its password.
    private async Task EnsureNotMorePrivilegedAsync(string username, CancellationToken ct)
    {
        var mine = await _permissions.GetUserPermissionsAsync(Actor, ct);
        if (mine.Contains(Permissions.All))
            return;

        var target = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim("username", username),
            new Claim("companyId", _current.CompanyId),
            new Claim("divisionId", _current.DivisionId),
            new Claim("departmentId", _current.DepartmentId)
        }));

        var theirs = await _permissions.GetUserPermissionsAsync(target, ct);
        if (theirs.Any(p => !mine.Contains(p)))
            throw new ArgumentException("You cannot manage a user who has more access than you.");
    }

    // Same encoding the login check and the existing system use.
    private static string Encode(string password)
    {
        var encoded = EnterpriseExtras.doConvertPwd(password);
        if (encoded.Length > PasswordColumnLength)
            throw new ArgumentException("Password is too long.");
        return encoded;
    }

    private Task AuditAsync(string username, string action, CancellationToken ct) =>
        _auditLog.LogPermissionChangeAsync(Actor, _current.CompanyId, username, action, ct: ct);
}
