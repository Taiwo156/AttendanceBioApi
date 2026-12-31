namespace AttendanceBioAPI.Data.Models;

/// <summary>The parts of a change that redirect money or change tax, so a second person approves them.</summary>
public sealed record GuardedDetails
{
    public string? BankName { get; init; }
    public string? AccountNumber { get; init; }
    public string? AccountName { get; init; }
    public decimal AnnualRent { get; init; }
}

/// <summary>Reference numbers, saved straight away.</summary>
public sealed record StatutoryIds
{
    public string? Tin { get; init; }
    public string? Pfa { get; init; }
    public string? RsaPin { get; init; }
    public string? NhfNumber { get; init; }
    public string? TaxState { get; init; }
}

public class PaymentDetailsRow
{
    public string EmployeeId { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string? BankName { get; set; }
    public string? AccountNumber { get; set; }
    public string? AccountName { get; set; }
    public decimal AnnualRent { get; set; }
    public string? Tin { get; set; }
    public string? Pfa { get; set; }
    public string? RsaPin { get; set; }
    public string? NhfNumber { get; set; }
    public string? TaxState { get; set; }
}

public class PaymentChangeRow
{
    public int Id { get; set; }
    public string EmployeeId { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public DateTime ChangedAt { get; set; }
    public string ChangedBy { get; set; } = string.Empty;
    public string CurrentJson { get; set; } = string.Empty;
    public string ProposedJson { get; set; } = string.Empty;
}
