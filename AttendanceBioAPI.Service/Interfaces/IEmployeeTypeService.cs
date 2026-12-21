using AttendanceBioApi.Models;

namespace AttendanceBioAPI.Service.Interfaces;

public interface IEmployeeTypeService
{
    Task<IEnumerable<EmployeeType>> GetAllAsync();
}