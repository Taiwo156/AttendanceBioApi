using AttendanceBioAPI.Data.Models;

namespace AttendanceBioAPI.Service.Interfaces;

public sealed record LoanInput
{
    /// <summary>Empty means the signed-in user.</summary>
    public string? EmployeeId { get; init; }
    public int LoanTypeId { get; init; }
    public decimal Principal { get; init; }
    public int Months { get; init; }
    public string StartMonth { get; init; } = string.Empty;    // yyyy-MM
    public string? Reason { get; init; }
}

/// <summary>Monthly take-home against loan deductions. TakeHome is null when no salary is set up.</summary>
public sealed record Affordability(
    decimal? TakeHome, decimal ExistingDeductions, decimal ProposedDeduction, decimal? LeftAfter,
    decimal? Percent, decimal Threshold, bool Warning);

public sealed record LoanPreview(
    decimal Principal, decimal Interest, decimal Total, decimal Installment,
    IReadOnlyList<LoanInstallment> Schedule, Affordability Affordability, string Currency);

public sealed record LoanSummary(StaffLoan Loan, bool CanDecide);

public sealed record LoanDetail(
    StaffLoan Loan, IReadOnlyList<LoanInstallment> Schedule, Affordability? Affordability, string Currency,
    bool CanDecide, bool CanWithdraw, bool CanPause, bool CanPayOff);

public sealed record LoanEmployee(string EmployeeId, string Name);
public sealed record LoanOptions(
    IReadOnlyList<LoanType> Types, IReadOnlyList<LoanEmployee> Employees, bool ForOthers, string Currency);

public interface ILoanService
{
    Task<IReadOnlyList<LoanType>> GetTypesAsync();
    Task SaveTypeAsync(LoanType type);

    Task<LoanOptions> GetOptionsAsync();
    Task<LoanPreview> PreviewAsync(LoanInput input);
    Task<int> RequestAsync(LoanInput input);

    /// <summary>Every loan for those who view or manage loans; otherwise the user's own.</summary>
    Task<IReadOnlyList<LoanSummary>> GetLoansAsync();
    Task<IReadOnlyList<LoanDetail>> GetAwaitingMeAsync();
    Task<LoanDetail?> GetLoanAsync(int id);

    Task<string> DecideAsync(int id, bool approve, string? comment);
    Task WithdrawAsync(int id);
    Task PauseAsync(int id, string month);
    Task PayOffAsync(int id, string note);

    /// <summary>Active loans and balances as pdf, xlsx or csv.</summary>
    Task<ReportFile> ReportAsync(string format);
}
