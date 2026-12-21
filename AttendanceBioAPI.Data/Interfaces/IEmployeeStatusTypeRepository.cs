using AttendanceBioApi.Models;

namespace AttendanceBioAPI.Data.Interfaces;

public interface IEmployeeStatusTypeRepository
{
    Task<IEnumerable<EmployeeStatusType>> GetAllAsync(
        string companyId,
        string divisionId,
        string departmentId);
}