using AttendanceBioApi.Models;

namespace AttendanceBioAPI.Data.Interfaces;

public interface IDepartmentRepository
{
    Task<IEnumerable<Department>> GetAllAsync(
        string companyId,
        string divisionId,
        string departmentId);
}