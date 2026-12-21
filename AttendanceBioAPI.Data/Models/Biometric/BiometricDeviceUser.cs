using System;
using System.Collections.Generic;
using System.Text;

namespace AttendanceBioAPI.Data.Models.Biometric
{
    public class BiometricDeviceUser
    {
        public string DeviceId { get; set; } = string.Empty;

        public int UserSerialNumber { get; set; }

        public string BiometricId { get; set; } = string.Empty;

        public string? Name { get; set; }

        public bool IsEnabled { get; set; }
        public DateTime? LastSeenAt { get; set; }
    }
}
