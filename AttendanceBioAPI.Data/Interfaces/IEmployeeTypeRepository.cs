using AttendanceBioApi.Models;

namespace AttendanceBioAPI.Data.Interfaces;

public interface IEmployeeTypeRepository
{
    Task<IEnumerable<EmployeeType>> GetAllAsync(
        string companyId,
        string divisionId,
        string departmentId);
}