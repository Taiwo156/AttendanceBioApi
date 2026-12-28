using AttendanceBioAPI.Data.Models;

namespace AttendanceBioAPI.Data.Interfaces;

public interface IPermissionRepository
{
    Task<IReadOnlyList<PermissionUserBasic>> ListUsersInScopeAsync(
        string companyId, string divisionId, string departmentId,
        CancellationToken ct = default);

    Task<bool> UserExistsAsync(
        string companyId, string divisionId, string departmentId,
        string username, CancellationToken ct = default);

    Task<IReadOnlyDictionary<string, bool>?> GetAccessColumnsForUserAsync(
        string companyId, string divisionId, string departmentId,
        string employeeId, IEnumerable<string> columns,
        CancellationToken ct = default);

    Task<IReadOnlyDictionary<string, IReadOnlyDictionary<string, bool>>> GetAccessColumnsForUsersAsync(
        string companyId, string divisionId, string departmentId,
        IEnumerable<string> usernames, IEnumerable<string> columns,
        CancellationToken ct = default);

    Task EnsureAccessRowAsync(
        string companyId, string divisionId, string departmentId,
        string employeeId, CancellationToken ct = default);

    Task UpdateAccessColumnsAsync(
        string companyId, string divisionId, string departmentId,
        string employeeId, IReadOnlyDictionary<string, bool> columnValues,
        CancellationToken ct = default);
}