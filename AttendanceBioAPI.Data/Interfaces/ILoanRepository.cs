using AttendanceBioAPI.Data.Models;

namespace AttendanceBioAPI.Data.Interfaces;

public interface ILoanRepository
{
    Task<IReadOnlyList<LoanType>> GetTypesAsync(Tenant tenant);
    /// <summary>False when another type already has the name, or the one being edited does not exist.</summary>
    Task<bool> SaveTypeAsync(Tenant tenant, LoanType type);

    /// <param name="forUser">Only loans where this person is the borrower or made the request.</param>
    Task<IReadOnlyList<StaffLoan>> GetLoansAsync(Tenant tenant, int? id = null, string? forUser = null, string? status = null);
    Task<IReadOnlyList<LoanInstallment>> GetScheduleAsync(int loanId);

    /// <summary>Null when the employee already has a request waiting.</summary>
    Task<int?> CreateAsync(Tenant tenant, StaffLoan loan, IReadOnlyList<LoanInstallment> schedule);
    Task<bool> ApproveAsync(Tenant tenant, int id, string user, string? comment, DateTime startMonth);
    /// <summary>Rejects or withdraws a waiting request.</summary>
    Task<bool> CloseRequestAsync(Tenant tenant, int id, string status, string user, string? comment);

    /// <summary>Moves that month's instalment, and all after it, one month later.</summary>
    Task<bool> PauseAsync(Tenant tenant, int id, DateTime month, string user);
    Task<bool> PayOffAsync(Tenant tenant, int id, string note);

    Task<IReadOnlyList<DueInstallment>> GetDueAsync(Tenant tenant, DateTime month);
    Task<bool> HasRunAsync(Tenant tenant, DateTime month, params string[] statuses);
    Task<bool> HasSubmittedRunAsync(Tenant tenant, string employeeId, DateTime fromMonth);
}
