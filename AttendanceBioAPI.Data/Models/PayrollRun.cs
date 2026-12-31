namespace AttendanceBioAPI.Data.Models;

public class PayrollRunRow
{
    public int Id { get; set; }
    public DateTime PeriodMonth { get; set; }
    public string Status { get; set; } = "Draft";
    public string? Preparers { get; set; }
    public DateTime? CalculatedAt { get; set; }
    public string? SubmittedBy { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? DecisionComment { get; set; }
    public int Employees { get; set; }
    public decimal GrossPay { get; set; }
    public decimal Paye { get; set; }
    public decimal NetPay { get; set; }
    public decimal EmployerCost { get; set; }
}

public class PayrollRunEmployeeRow
{
    public string EmployeeId { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string? Department { get; set; }
    public decimal GrossPay { get; set; }
    public decimal Paye { get; set; }
    public decimal Deductions { get; set; }
    public decimal NetPay { get; set; }
    public decimal EmployerCost { get; set; }
    public string PayslipJson { get; set; } = string.Empty;
}

public class PayrollAdjustmentRow
{
    public int Id { get; set; }
    public string EmployeeId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Kind { get; set; } = "P";
    public decimal Amount { get; set; }
    public string? Note { get; set; }
    public string AddedBy { get; set; } = string.Empty;
}

/// <summary>A line posted to the payroll history when a run is approved.</summary>
public record PostedLine(string EmployeeId, string Code, string Kind, string Name, decimal Amount, bool Taxable);

/// <summary>One employee's payslip in an approved run.</summary>
public class ApprovedSlipRow
{
    public int RunId { get; set; }
    public DateTime PeriodMonth { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string EmployeeId { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string? Department { get; set; }
    public decimal GrossPay { get; set; }
    public decimal NetPay { get; set; }
    public string PayslipJson { get; set; } = string.Empty;
}

public class StaffPayDetails
{
    public string? PfaName { get; set; }
    public string? AccountName { get; set; }
    public string? NhfNumber { get; set; }
    public string? RsaPin { get; set; }
    public string? Tin { get; set; }
    public string? TaxState { get; set; }
    public string EmployeeId { get; set; } = string.Empty;
    public string? Designation { get; set; }
    public string? Branch { get; set; }
    public string? BankName { get; set; }
    public string? AccountNo { get; set; }
    public string? SortCode { get; set; }
}

public class CompanyLetterhead
{
    public string? Name { get; set; }
    public string? Address1 { get; set; }
    public string? Address2 { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
}
