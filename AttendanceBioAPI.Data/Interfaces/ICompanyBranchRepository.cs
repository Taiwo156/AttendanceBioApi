using AttendanceBioApi.Models;

namespace AttendanceBioAPI.Data.Interfaces;

public interface ICompanyBranchRepository
{
    Task<IEnumerable<CompanyBranch>> GetAllAsync(
        string companyId,
        string divisionId,
        string departmentId);
}