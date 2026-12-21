namespace AttendanceBioApi.Data.Models;

public class CompanyProfile
{
    public string CompanyId { get; set; } = string.Empty;
    public string DivisionId { get; set; } = string.Empty;
    public string DepartmentId { get; set; } = string.Empty;
    public string? CompanyName { get; set; }
    public string? CompanyAddress1 { get; set; }
    public string? CompanyCity { get; set; }
    public string? CompanyState { get; set; }
    public string? CompanyCountry { get; set; }
    public string? FedTaxID { get; set; }
    public string? CompanyEmail { get; set; }
    public string? CompanyPhone { get; set; }
    public string? CompanyWebAddress { get; set; }
    public string? CompanyLogoUrl { get; set; }
    public string? CompanyLogoFilename { get; set; }
    public string? CurrencyID { get; set; }
}