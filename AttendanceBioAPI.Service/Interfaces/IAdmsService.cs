using AttendanceBioApi.Models;

namespace AttendanceBioAPI.Service.Interfaces;

public interface IAdmsService
{
    Task ProcessAdmsAttendanceAsync(BiometricDevice device, string rawBody);
}