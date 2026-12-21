using System;
using System.Collections.Generic;
using System.Text;

namespace AttendanceBioAPI.Data.Models.Request
{
    public class CreateLeaveRequest
    {
        public string EmployeeId { get; set; } = string.Empty;
        public string LeaveType { get; set; } = string.Empty;
        public DateTime DateFrom { get; set; }
        public DateTime DateTo { get; set; }
        public string? Reason { get; set; }
    }

    public class UpdateLeaveRequest
    {
        public string LeaveType { get; set; } = string.Empty;
        public DateTime DateFrom { get; set; }
        public DateTime DateTo { get; set; }
        public string? Reason { get; set; }
    }

    public class DecideLeaveRequest
    {
        public string? Reason { get; set; }
    }
}
