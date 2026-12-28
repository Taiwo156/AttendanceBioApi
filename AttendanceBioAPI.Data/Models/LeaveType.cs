using System;
using System.Collections.Generic;
using System.Text;

namespace AttendanceBioAPI.Data.Models
{
    public class LeaveType
    {
        public string CompanyId { get; set; } = string.Empty;
        public string DivisionId { get; set; } = string.Empty;
        public string DepartmentId { get; set; } = string.Empty;
        public string LeaveTypeId { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool? Payable { get; set; }
        public bool? OnPayroll { get; set; }
        public bool? CalcOnLeaveDays { get; set; }
        public short? MaximumDays { get; set; }
        public string? MaxWorkingdays { get; set; }
        public string? UsagePeriod { get; set; }
        public string? BranchCode { get; set; }
        public string? LeaveGender { get; set; }
        public string? PayTypeID { get; set; }
        public bool? CarryOver { get; set; }
        public bool? ActiveYN { get; set; }

        /// <summary>Saturdays and Sundays do not count as leave days.</summary>
        public bool? ExcludeWeekends { get; set; }
    }
}
