using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Service.Interfaces;
using Microsoft.Extensions.Logging;

namespace AttendanceBioAPI.Service;

public class AdmsService : IAdmsService
{
    private readonly ILogger<AdmsService> _logger;
    private readonly IDeviceSyncService _deviceSyncService; 

    public AdmsService(
        ILogger<AdmsService> logger,
        IDeviceSyncService deviceSyncService)
    {
        _logger = logger;
        _deviceSyncService = deviceSyncService;
    }

    public async Task ProcessAdmsAttendanceAsync(BiometricDevice device, string rawBody)
    {
        var punches = new List<AttendancePunch>();
        var lines = rawBody.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);

        foreach (var line in lines)
        {
            var parts = line.Trim().Split(new[] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length >= 3)
            {
                var pin = parts[0];
                var timeStr = $"{parts[1]} {parts[2]}";
                var status = parts.Length > 3 ? parts[3] : "0";

                if (DateTime.TryParse(timeStr, out var time))
                {
                    punches.Add(new AttendancePunch
                    {
                        BiometricId = pin.Trim(),
                        PunchTime = time,
                        PunchState = status.Trim(),
                        DeviceId = device.DeviceId
                    });
                }
            }
        }

        if (punches.Count > 0)
        {
            _logger.LogInformation("Parsed {Count} punches from ADMS device {DeviceName}", punches.Count, device.DeviceName);
            await _deviceSyncService.ProcessAdmsPunchesAsync(device, punches);
        }
    }
}