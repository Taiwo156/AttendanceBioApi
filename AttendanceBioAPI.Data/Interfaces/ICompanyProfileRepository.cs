using AttendanceBioApi.Data.Models;
using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Models.Requests;

namespace AttendanceBioAPI.Data.Interfaces;

public interface ICompanyProfileRepository
{
    Task<CompanyProfile?> GetAsync(
        string companyId, string divisionId, string departmentId,
        CancellationToken ct = default);

    Task UpdateAsync(CompanyProfile profile, CancellationToken ct = default);


    Task<QueryFilterResult<CompanyProfile>> GetAllCompaniesAsync(
        ListFilterRequest request,
        CancellationToken ct = default);
    Task CreateCompanyAsync(CreateCompanyRequest request, CancellationToken ct = default);
}