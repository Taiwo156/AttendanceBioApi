using AttendanceBioApi.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace AttendanceBioAPI.Service.Interfaces
{
    public interface IEmployeeStatusTypeService
    {
        Task<IEnumerable<EmployeeStatusType>> GetAllAsync();
    }
}
