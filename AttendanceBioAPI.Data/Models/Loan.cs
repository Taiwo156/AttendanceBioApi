namespace AttendanceBioAPI.Data.Models;

public class LoanType
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int MaxTenureMonths { get; set; }
    public decimal InterestRate { get; set; }
    public decimal MaxDeductionPercent { get; set; } = 40;
    public bool Active { get; set; } = true;
}

public class StaffLoan
{
    public int Id { get; set; }
    public string EmployeeId { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public int LoanTypeId { get; set; }
    public string LoanType { get; set; } = string.Empty;
    public decimal MaxDeductionPercent { get; set; }
    public decimal Principal { get; set; }
    public decimal InterestRate { get; set; }
    public decimal Interest { get; set; }
    public decimal TotalRepayable { get; set; }
    public int TenureMonths { get; set; }
    public decimal MonthlyInstallment { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal RemainingBalance { get; set; }
    public DateTime StartMonth { get; set; }
    public DateTime? CompletionMonth { get; set; }

    /// <summary>"Paused" is shown for an active loan with a paused month still ahead.</summary>
    public string Status { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public string RequestedBy { get; set; } = string.Empty;
    public DateTime RequestedAt { get; set; }
    public string? DecidedBy { get; set; }
    public string? DecisionComment { get; set; }
    public string? ClosingNote { get; set; }
}

public class LoanInstallment
{
    public int Id { get; set; }
    public int InstallmentNo { get; set; }
    public DateTime DueMonth { get; set; }
    public decimal Principal { get; set; }
    public decimal Interest { get; set; }
    public decimal Amount { get; set; }
    public string Status { get; set; } = "Scheduled";
}

/// <summary>The one instalment of an active loan that a month's payroll should take.</summary>
public class DueInstallment
{
    public int ScheduleId { get; set; }
    public string EmployeeId { get; set; } = string.Empty;
    public string LoanType { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

/// <summary>A loan line on an approved payslip.</summary>
public sealed record LoanDeduction(int ScheduleId, decimal Amount);
