using AttendanceBioApi.Data.Models;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Data.Models.Request;
using AttendanceBioAPI.Data.Models.Requests;

namespace AttendanceBioAPI.Service.Interfaces;

public interface ICompanyService
{
    Task<CompanyProfile?> GetProfileAsync(CancellationToken ct = default);
    Task<(bool Success, string Message)> UpdateProfileAsync(
        UpdateCompanyProfileRequest request);

    Task<CompanyStandard?> GetStandardAsync(CancellationToken ct = default);
    Task<(bool Success, string Message)> UpdateStandardAsync(
        UpdateCompanyStandardRequest request);

    Task<QueryFilterResult<CompanyProfile>> GetAllCompaniesAsync(
        ListFilterRequest request, CancellationToken ct = default);


    Task<(bool Success, string Message)> CreateCompanyAsync(CreateCompanyRequest request);
}