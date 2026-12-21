using AttendanceBioApi.Data.Models;
using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Data.Models.Request;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Helpers;
using AttendanceBioAPI.Service.Interfaces;

namespace AttendanceBioAPI.Service;

public class CompanyService : ICompanyService
{
    private readonly ICompanyProfileRepository _profileRepo;
    private readonly ICompanyStandardRepository _standardRepo;
    private readonly ICurrentUserService _currentUser;
    private readonly SecurityHelper _securityHelper; 

    public CompanyService(
        ICompanyProfileRepository profileRepo,
        ICompanyStandardRepository standardRepo,
        ICurrentUserService currentUser,
        SecurityHelper securityHelper)
    {
        _profileRepo = profileRepo;
        _standardRepo = standardRepo;
        _currentUser = currentUser;
        _securityHelper = securityHelper;
    }

    public Task<CompanyProfile?> GetProfileAsync(CancellationToken ct = default) =>
        _profileRepo.GetAsync(
            _currentUser.CompanyId,
            _currentUser.DivisionId,
            _currentUser.DepartmentId, ct);

    public async Task<(bool Success, string Message)> UpdateProfileAsync(
        UpdateCompanyProfileRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CompanyName))
            return (false, "Company name is required.");

        var existing = await _profileRepo.GetAsync(
            _currentUser.CompanyId,
            _currentUser.DivisionId,
            _currentUser.DepartmentId);

        if (existing is null)
            return (false, "Company record not found.");

        existing.CompanyName = request.CompanyName.Trim();
        existing.CompanyAddress1 = request.CompanyAddress1;
        existing.CompanyCity = request.CompanyCity;
        existing.CompanyState = request.CompanyState;
        existing.CompanyCountry = request.CompanyCountry;
        existing.FedTaxID = request.FedTaxID;
        existing.CompanyEmail = request.CompanyEmail;
        existing.CompanyPhone = request.CompanyPhone;
        existing.CompanyWebAddress = request.CompanyWebAddress;
        existing.CompanyLogoUrl = request.CompanyLogoUrl;
        existing.CompanyLogoFilename = request.CompanyLogoFilename;
        existing.CurrencyID = request.CurrencyID;

        await _profileRepo.UpdateAsync(existing);
        return (true, "Company profile saved.");
    }

    public Task<CompanyStandard?> GetStandardAsync(CancellationToken ct = default) =>
        _standardRepo.GetAsync(
            _currentUser.CompanyId,
            _currentUser.DivisionId,
            _currentUser.DepartmentId, ct);

    public async Task<(bool Success, string Message)> UpdateStandardAsync(
        UpdateCompanyStandardRequest request)
    {
        var existing = await _standardRepo.GetAsync(
            _currentUser.CompanyId,
            _currentUser.DivisionId,
            _currentUser.DepartmentId);

        var standard = existing ?? new CompanyStandard
        {
            CompanyId = _currentUser.CompanyId,
            DivisionId = _currentUser.DivisionId,
            DepartmentId = _currentUser.DepartmentId,
        };

        standard.TaxFiscalYear = request.TaxFiscalYear;
        standard.CurrentPeriod = request.CurrentPeriod;
        standard.Prorate = request.Prorate;
        standard.PorationBasis = request.PorationBasis;
        standard.GrossUpNonStatutoryforTax = request.GrossUpNonStatutoryforTax;

        standard.ResumptionTime = ParseTimeOnly(request.ResumptionTime);
        standard.GraceTime = ParseTimeOnly(request.GraceTime);
        standard.WorkingHrs = request.WorkingHrs;
        standard.WorkingDays = request.WorkingDays;

        standard.BioSaturday = request.BioSaturday;
        standard.BioSunday = request.BioSunday;
        standard.NoofLatenessAsAbsent = request.NoofLatenessAsAbsent;
        standard.LeaveDaysWithWeekends = request.LeaveDaysWithWeekends;
        standard.AutoPromotion = request.AutoPromotion;
        standard.EmployeeProbationPeriod = request.EmployeeProbationPeriod;

        await _standardRepo.UpdateAsync(standard);
        return (true, "Company settings saved.");
    }

    private static DateTime? ParseTimeOnly(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        return TimeSpan.TryParse(input, out var ts)
            ? new DateTime(1900, 1, 1).Add(ts)
            : null;
    }

    public async Task<QueryFilterResult<CompanyProfile>> GetAllCompaniesAsync(
            ListFilterRequest request, CancellationToken ct = default)
    {
        return await _profileRepo.GetAllCompaniesAsync(request, ct);
    }
    public async Task<(bool Success, string Message)> CreateCompanyAsync(CreateCompanyRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CompanyId) || string.IsNullOrWhiteSpace(request.CompanyName))
            return (false, "Company ID and Name are required.");

        if (string.IsNullOrWhiteSpace(request.AdminUsername) || string.IsNullOrWhiteSpace(request.AdminPassword))
            return (false, "Admin username and password are required.");

        var encryptedPassword = _securityHelper.Encrypt(request.AdminPassword);
        request.AdminPassword = encryptedPassword;
        request.CompanyId = request.CompanyId.Trim().ToUpper();

        try
        {
            await _profileRepo.CreateCompanyAsync(request);
            return (true, "Company and Admin User created successfully.");
        }
        catch (Exception)
        {
            return (false, "Failed to create company. The Company ID or Username might already exist.");
        }
    }
}