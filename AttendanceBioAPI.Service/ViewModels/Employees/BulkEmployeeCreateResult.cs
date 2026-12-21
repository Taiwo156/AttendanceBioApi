using System;
using System.Collections.Generic;
using System.Text;

namespace AttendanceBioAPI.Service.ViewModels.Employees
{
    public class BulkEmployeeCreateResult
    {
        public int RowNumber { get; set; }

        public string? RequestedEmployeeId { get; set; }

        public string? EmployeeBiometricId { get; set; }

        public bool Success { get; set; }

        public string Message { get; set; } = string.Empty;

        public string? EmployeeId { get; set; }
    }
}
