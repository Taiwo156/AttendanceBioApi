using System.Security.Claims;
using AttendanceBioAPI.Data.Models;

namespace AttendanceBioAPI.Service.Interfaces;

public interface IPermissionService
{
    Task<IReadOnlySet<string>> GetUserPermissionsAsync(ClaimsPrincipal user, CancellationToken ct = default);

    Task<IReadOnlyList<AccessUserSummary>> GetUsersAsync(ClaimsPrincipal user, CancellationToken ct = default);

    Task<string> GetEmployeeIdAsync(ClaimsPrincipal user, CancellationToken ct = default);

    Task<bool> SaveUserAsync(
        ClaimsPrincipal user,
        string employeeId,
        IEnumerable<string> grantedKeys,
        CancellationToken ct = default);
}