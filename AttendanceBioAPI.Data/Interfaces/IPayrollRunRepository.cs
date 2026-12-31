using AttendanceBioAPI.Data.Models;

namespace AttendanceBioAPI.Data.Interfaces;

public interface IPayrollRunRepository
{
    Task<IReadOnlyList<PayrollRunRow>> GetRunsAsync(Tenant tenant, int? id = null);

    Task<IReadOnlyList<ApprovedSlipRow>> GetApprovedSlipsAsync(Tenant tenant, string? employeeId = null, int? runId = null);
    Task<IReadOnlyList<StaffPayDetails>> GetStaffPayDetailsAsync(Tenant tenant);
    Task<CompanyLetterhead?> GetLetterheadAsync(Tenant tenant);

    /// <summary>True when the month already has payroll that did not come from this app.</summary>
    Task<bool> MonthHasOtherPayrollAsync(Tenant tenant, DateTime month);

    /// <summary>Null when the month already has a run.</summary>
    Task<int?> CreateRunAsync(Tenant tenant, DateTime month);
    Task<bool> DeleteDraftAsync(Tenant tenant, int id);

    /// <summary>Replaces the calculated payslips of a draft. False when it is no longer a draft.</summary>
    Task<bool> SaveCalculationAsync(Tenant tenant, int id, IReadOnlyList<PayrollRunEmployeeRow> rows, string user);

    Task<IReadOnlyList<PayrollRunEmployeeRow>> GetEmployeesAsync(int runId);
    Task<IReadOnlyList<PayrollAdjustmentRow>> GetAdjustmentsAsync(int runId);
    Task AddAdjustmentAsync(int runId, PayrollAdjustmentRow adjustment);
    Task<bool> DeleteAdjustmentAsync(int runId, int adjustmentId);

    Task<bool> SubmitAsync(Tenant tenant, int id, string user);
    Task<bool> ReturnToDraftAsync(Tenant tenant, int id, string? comment);

    /// <summary>
    /// Marks a submitted run approved and posts it to the payroll history in one transaction.
    /// False when it is no longer waiting.
    /// </summary>
    Task<bool> ApproveAsync(
        Tenant tenant, int id, string user, string? comment, IReadOnlyList<PostedLine> lines, string currency,
        IReadOnlyList<LoanDeduction> loans);
}
