using AttendanceBioAPI.Data.Models.Requests;

namespace AttendanceBioAPI.Service.Interfaces;

/// <summary>Manages login accounts. Rule violations throw ArgumentException.</summary>
public interface IUserAccountService
{
    /// <summary>
    /// Editing or deleting an employee also changes or removes their login.
    /// Returns why the current user may not do it, or null when they may.
    /// </summary>
    Task<string?> CheckEmployeeChangeAsync(string employeeId, bool deleting, bool stillActive, CancellationToken ct = default);

    Task<IReadOnlyList<UserAccount>> ListAsync(CancellationToken ct = default);
    Task CreateAsync(CreateUserRequest request, CancellationToken ct = default);
    Task<bool> UpdateAsync(string username, SaveUserRequest request, CancellationToken ct = default);
    Task<bool> ResetPasswordAsync(string username, string password, CancellationToken ct = default);
}
