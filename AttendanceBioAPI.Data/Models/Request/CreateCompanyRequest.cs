namespace AttendanceBioAPI.Data.Models.Requests;

public class CreateCompanyRequest
{
    public string CompanyId { get; set; } = string.Empty;
    public string CompanyName { get; set; } = string.Empty;
    public string CompanyEmail { get; set; } = string.Empty;

    public string AdminUsername { get; set; } = string.Empty;
    public string AdminPassword { get; set; } = string.Empty;

    public string? ParentCompanyId { get; set; }
}