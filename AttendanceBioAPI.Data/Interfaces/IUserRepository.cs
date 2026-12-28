using AttendanceBioApi.Models.Auth;

namespace AttendanceBioAPI.Data.Interfaces;

public interface IUserRepository
{
    Task<Users?> GetByCredentialsAsync(
        string companyId,
        string username);

    Task<Users?> GetByRefreshTokenAsync(
        string refreshToken);

    Task UpdateRefreshTokenAsync(
        string companyId,
        string divisionId,
        string departmentId,
        string username,
        string refreshToken,
        DateTime refreshTokenExpiry);

    Task ClearRefreshTokenAsync(
        string companyId,
        string divisionId,
        string departmentId,
        string username);

    Task<IReadOnlyList<AttendanceBioAPI.Data.Models.Requests.UserAccount>> ListAccountsAsync(
        string companyId, string divisionId, string departmentId, CancellationToken ct = default);

    Task<bool> UsernameExistsAsync(string companyId, string username, CancellationToken ct = default);

    Task CreateAccountAsync(
        string companyId, string divisionId, string departmentId,
        AttendanceBioAPI.Data.Models.Requests.CreateUserRequest request, string passwordHash,
        CancellationToken ct = default);

    Task<bool> UpdateAccountAsync(
        string companyId, string divisionId, string departmentId, string username,
        AttendanceBioAPI.Data.Models.Requests.SaveUserRequest request, CancellationToken ct = default);

    Task<bool> SetPasswordAsync(
        string companyId, string divisionId, string departmentId, string username,
        string passwordHash, CancellationToken ct = default);

    Task RecordLoginAsync(string companyId, string divisionId, string departmentId, string username);
    Task<bool> LoginExistsAsync(string companyId, string divisionId, string departmentId, string username, CancellationToken ct = default);
}
