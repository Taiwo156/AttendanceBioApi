using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Service.Payroll;

namespace AttendanceBioAPI.Service.Interfaces;

/// <summary>ScheduleId is set on a loan repayment, naming the instalment it pays.</summary>
public sealed record PayslipLine(string Code, string Name, decimal Amount, bool OneOff, int? ScheduleId = null);

public sealed record Payslip(
    IReadOnlyList<PayslipLine> Earnings, IReadOnlyList<PayslipLine> Deductions, PayResult Result,
    int DaysPaid, int DaysInMonth);

public sealed record RunEmployee(
    string EmployeeId, string Name, string? Department, decimal GrossPay, decimal Paye, decimal Deductions,
    decimal NetPay, decimal EmployerCost, Payslip Payslip, string? BankIssue);

public sealed record RunDetail(
    PayrollRunRow Run, string Currency, IReadOnlyList<RunEmployee> Employees,
    IReadOnlyList<PayrollAdjustmentRow> Adjustments, IReadOnlyList<string> NotIncluded, int PendingSalaryChanges,
    string? WaitingFor, bool CanDecide, bool CanWithdraw, bool CanManage);

public sealed record AdjustmentInput(string EmployeeId, string Code, decimal Amount, string? Note);

public interface IPayrollRunService
{
    Task<IReadOnlyList<PayrollRunRow>> GetRunsAsync();

    /// <summary>Submitted runs the signed-in user can decide.</summary>
    Task<IReadOnlyList<PayrollRunRow>> GetAwaitingMeAsync();

    /// <summary>Null when the run does not exist or the user may not see it.</summary>
    Task<RunDetail?> GetRunAsync(int id);

    Task<int> CreateAsync(string month);
    Task CalculateAsync(int id);
    Task AddAdjustmentAsync(int id, AdjustmentInput input);
    Task RemoveAdjustmentAsync(int id, int adjustmentId);
    Task DeleteAsync(int id);
    Task SubmitAsync(int id);
    Task WithdrawAsync(int id);
    Task<string> DecideAsync(int id, bool approve, string? comment);

    Task<IReadOnlyList<WorkflowStep>> GetApprovalStepsAsync();
    Task SaveApprovalStepsAsync(IReadOnlyList<WorkflowStep> steps);
}
