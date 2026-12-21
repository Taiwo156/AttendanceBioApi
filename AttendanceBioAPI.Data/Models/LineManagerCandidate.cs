using System;
using System.Collections.Generic;
using System.Text;

namespace AttendanceBioAPI.Data.Models
{
    public class LineManagerCandidate
    {
        public string EmployeeId { get; set; } = string.Empty;
        public string? EmployeeName { get; set; }
        public string? EmployeeFirstname { get; set; }
        public string? EmployeeOthername { get; set; }
    }
}
