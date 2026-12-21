using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Models;

namespace AttendanceBioAPI.Data.Interfaces;

public interface ICompanyStandardRepository
{
    Task<CompanyStandard?> GetAsync(
        string companyId, string divisionId, string departmentId,
        CancellationToken ct = default);

    Task UpdateAsync(CompanyStandard standard, CancellationToken ct = default);
}