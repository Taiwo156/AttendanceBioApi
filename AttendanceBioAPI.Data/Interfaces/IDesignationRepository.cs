using AttendanceBioApi.Models;

namespace AttendanceBioAPI.Data.Interfaces;

public interface IDesignationRepository
{
    Task<IEnumerable<Designation>> GetAllAsync(
        string companyId,
        string divisionId,
        string departmentId);
}