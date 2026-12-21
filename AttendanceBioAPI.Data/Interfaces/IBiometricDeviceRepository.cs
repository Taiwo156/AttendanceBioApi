using AttendanceBioApi.Models;
using AttendanceBioApi.Models.Auth;
using AttendanceBioApi.Models.Requests;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Models.Biometric;
using AttendanceBioAPI.Data.Models.Requests;

namespace AttendanceBioAPI.Data.Interfaces;

public interface IBiometricDeviceRepository
{

    // Used by API endpoints that need filtering, sorting and pagination
    Task<QueryFilterResult<BiometricDevice>> GetAllAsync(
        ListFilterRequest request,
        AuthenticatedUser loggedInUser,
        CancellationToken cancellationToken = default);

    // Used by background attendance synchronization
    Task<IReadOnlyCollection<BiometricDevice>> GetAllForSyncAsync(
        CancellationToken cancellationToken = default);

    Task<BiometricDevice?> GetBySerialNumberAsync(string serialNumber, CancellationToken ct = default);

    Task<BiometricDevice?> GetByIdAsync(
        string deviceId,
        CancellationToken cancellationToken = default);

    Task<BiometricDevice> CreateAsync(
        BiometricDevice device,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateAsync(
        BiometricDevice device,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        string deviceId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<BiometricDeviceUser>> GetEmployeesForPushAsync(
    string companyId,
    string divisionId,
    string departmentId,
    CancellationToken cancellationToken = default);

    Task<DateTime?> GetLastSyncAttemptBySerialAsync(
    string serialNumber,
    string companyId,
    CancellationToken cancellationToken = default);

    Task<bool> TriggerSyncAsync(
    string serialNumber,
    List<string>? pins,
    CancellationToken cancellationToken = default);

    Task<bool> TriggerDeleteAsync(
        string serialNumber,
        List<string>? pins,
        CancellationToken cancellationToken = default);

    Task<string> GenerateAndConsumeCommandsAsync(
        string serialNumber,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<Employee>> GetActiveEmployeesForDeviceAsync(
    string companyId,
    string divisionId,
    string departmentId,
    CancellationToken cancellationToken = default);

    Task<bool> TriggerQueryUsersAsync(
    string serialNumber,
    CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<BiometricDeviceUser>> GetStoredDeviceUsersAsync(
        string serialNumber,
        CancellationToken cancellationToken = default);

    Task UpsertDeviceUsersAsync(
        string serialNumber,
        IEnumerable<BiometricDeviceUser> users,
        CancellationToken cancellationToken = default);

    Task SavePunchAsync(
    string serialNumber,
    string pin,
    DateTime punchTime,
    string punchState,
    CancellationToken cancellationToken = default);
}


