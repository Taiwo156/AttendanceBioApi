namespace AttendanceBioAPI.Data.Models;

public class DecisionNotice
{
    /// <summary>Loan, Salary, Payment, Leave or Payroll.</summary>
    public string Kind { get; set; } = string.Empty;
    public string Reference { get; set; } = string.Empty;
    public string? Subject { get; set; }
    public string? Detail { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Comment { get; set; }
    public DateTime At { get; set; }
}

/// <summary>An employee whose latest salary change was turned down.</summary>
public class SalaryRejection
{
    public string EmployeeId { get; set; } = string.Empty;
    public string? DecidedBy { get; set; }
    public string? DecisionComment { get; set; }
}
