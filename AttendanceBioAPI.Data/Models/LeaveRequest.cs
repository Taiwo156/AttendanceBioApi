using System;
using System.Collections.Generic;
using System.Text;

namespace AttendanceBioAPI.Data.Models
{
    public class LeaveRequest
    {
        public string CompanyId { get; set; } = string.Empty;
        public string DivisionId { get; set; } = string.Empty;
        public string DepartmentId { get; set; } = string.Empty;

        public string RequestId { get; set; } = string.Empty;
        public string EmployeeId { get; set; } = string.Empty;
        public string? EmployeeName { get; set; }

        public string LeaveType { get; set; } = string.Empty;
        public string? LeaveTypeDescription { get; set; }

        public DateTime DateFrom { get; set; }
        public DateTime DateTo { get; set; }
        public int? DaysRequested { get; set; }

        public string? Reason { get; set; }
        public string? Status { get; set; }
        public string? BranchCode { get; set; }

        public DateTime? RequestedAt { get; set; }
        public string? RequestedBy { get; set; }

        public bool? Approved { get; set; }
        public string? DecidedBy { get; set; }
        public DateTime? DecidedAt { get; set; }
        public string? DecisionReason { get; set; }

        /// <summary>Who a pending request is waiting for.</summary>
        public string? WaitingFor { get; set; }

        /// <summary>Whether the current user may approve or reject it now.</summary>
        public bool CanDecide { get; set; }
    }
}
