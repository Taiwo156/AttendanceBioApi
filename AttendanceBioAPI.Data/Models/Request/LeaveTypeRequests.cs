using System;
using System.Collections.Generic;
using System.Text;

namespace AttendanceBioAPI.Data.Models.Request
{
    public class CreateLeaveTypeRequest
    {
        public string LeaveTypeId { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool Payable { get; set; } = true;
        public bool OnPayroll { get; set; }
        public bool CalcOnLeaveDays { get; set; }
        public short MaximumDays { get; set; }
        public string? MaxWorkingdays { get; set; }
        public string? UsagePeriod { get; set; }
        public string? LeaveGender { get; set; }
        public string? PayTypeID { get; set; }
        public bool CarryOver { get; set; }
        public bool ActiveYN { get; set; } = true;
        public bool ExcludeWeekends { get; set; }
    }

    public class UpdateLeaveTypeRequest
    {
        public string? Description { get; set; }
        public bool Payable { get; set; }
        public bool OnPayroll { get; set; }
        public bool CalcOnLeaveDays { get; set; }
        public short MaximumDays { get; set; }
        public string? MaxWorkingdays { get; set; }
        public string? UsagePeriod { get; set; }
        public string? LeaveGender { get; set; }
        public string? PayTypeID { get; set; }
        public bool CarryOver { get; set; }
        public bool ActiveYN { get; set; }
        public bool ExcludeWeekends { get; set; }
    }
}
