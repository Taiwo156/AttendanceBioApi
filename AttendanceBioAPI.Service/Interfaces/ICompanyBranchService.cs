using AttendanceBioApi.Models;

namespace AttendanceBioAPI.Service.Interfaces
{
    public interface ICompanyBranchService
    {
        Task<IEnumerable<CompanyBranch>> GetAllAsync();
    }
}
