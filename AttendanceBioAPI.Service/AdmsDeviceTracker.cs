using System.Collections.Concurrent;

namespace AttendanceBioAPI.Service;

public interface IAdmsDeviceTracker
{
    void TrackPing(string serialNumber);
    DateTime? GetLastPing(string serialNumber);
}

public class AdmsDeviceTracker : IAdmsDeviceTracker
{
    private readonly ConcurrentDictionary<string, DateTime> _pings = new(StringComparer.OrdinalIgnoreCase);

    public void TrackPing(string serialNumber)
    {
        if (string.IsNullOrWhiteSpace(serialNumber)) return;
        _pings[serialNumber.Trim()] = DateTime.UtcNow;
    }

    public DateTime? GetLastPing(string serialNumber)
    {
        return _pings.TryGetValue(serialNumber.Trim(), out var time) ? time : null;
    }
}