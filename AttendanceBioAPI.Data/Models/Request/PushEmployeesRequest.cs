using System;
using System.Collections.Generic;
using System.Text;

namespace AttendanceBioAPI.Data.Models.Request
{
    public class PushEmployeesRequest
    {
        public List<string>? EmployeeIds { get; set; }
    }
}
