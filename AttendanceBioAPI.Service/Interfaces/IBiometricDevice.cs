using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Models.Biometric;

namespace AttendanceBioAPI.Service.Interfaces;

public interface IBiometricDevice
{
    Task<bool> ConnectAsync(CancellationToken cancellationToken = default);

    Task DisconnectAsync();

    Task<IReadOnlyCollection<AttendancePunch>> GetAttendancePunchesAsync(CancellationToken cancellationToken = default);


    Task<IReadOnlyCollection<BiometricDeviceUser>> GetRegisteredUsersAsync(
        CancellationToken cancellationToken = default);

    Task<bool> PushUsersAsync(
    IReadOnlyCollection<BiometricDeviceUser> users,
    CancellationToken cancellationToken = default);

}
