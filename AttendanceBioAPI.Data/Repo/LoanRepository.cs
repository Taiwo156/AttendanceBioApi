using AttendanceBioApi.Data.Database;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using Dapper;
using Microsoft.Data.SqlClient;

namespace AttendanceBioAPI.Data.Repo;

public class LoanRepository : ILoanRepository
{
    private const string InTenant =
        "CompanyID = @CompanyId AND DivisionID = @DivisionId AND DepartmentID = @DepartmentId";

    private const string LoanInTenant =
        "l.CompanyID = @CompanyId AND l.DivisionID = @DivisionId AND l.DepartmentID = @DepartmentId";

    private readonly ISqlConnectionFactory _factory;

    public LoanRepository(ISqlConnectionFactory factory) => _factory = factory;

    public async Task<IReadOnlyList<LoanType>> GetTypesAsync(Tenant tenant)
    {
        using var connection = _factory.Create();

        return (await connection.QueryAsync<LoanType>($"""
            SELECT Id, Name, MaxTenureMonths, InterestRate, MaxDeductionPercent, Active
            FROM dbo.LoanTypes WHERE {InTenant} ORDER BY Name
            """, For(tenant))).ToList();
    }

    public async Task<bool> SaveTypeAsync(Tenant tenant, LoanType type)
    {
        using var connection = _factory.Create();
        var values = For(tenant, new
        {
            type.Id, type.Name, type.MaxTenureMonths, type.InterestRate, type.MaxDeductionPercent, type.Active
        });

        return await connection.ExecuteScalarAsync<int>($"""
            IF EXISTS (SELECT 1 FROM dbo.LoanTypes WHERE {InTenant} AND Name = @Name AND Id <> @Id)
                SELECT 0;
            ELSE IF @Id = 0
            BEGIN
                INSERT INTO dbo.LoanTypes
                    (CompanyID, DivisionID, DepartmentID, Name, MaxTenureMonths, InterestRate, MaxDeductionPercent, Active)
                VALUES (@CompanyId, @DivisionId, @DepartmentId, @Name, @MaxTenureMonths, @InterestRate, @MaxDeductionPercent, @Active);
                SELECT 1;
            END
            ELSE
            BEGIN
                UPDATE dbo.LoanTypes
                SET Name = @Name, MaxTenureMonths = @MaxTenureMonths, InterestRate = @InterestRate,
                    MaxDeductionPercent = @MaxDeductionPercent, Active = @Active
                WHERE {InTenant} AND Id = @Id;
                SELECT @@ROWCOUNT;
            END
            """, values) > 0;
    }

    public async Task<IReadOnlyList<StaffLoan>> GetLoansAsync(
        Tenant tenant, int? id = null, string? forUser = null, string? status = null)
    {
        using var connection = _factory.Create();

        return (await connection.QueryAsync<StaffLoan>($"""
            SELECT l.Id, l.EmployeeID AS EmployeeId, ISNULL(NULLIF(e.EmployeeName, ''), l.EmployeeID) AS EmployeeName,
                   l.LoanTypeId, t.Name AS LoanType, t.MaxDeductionPercent, l.Principal, l.InterestRate, l.Interest,
                   l.TotalRepayable, l.TenureMonths, l.MonthlyInstallment, l.AmountPaid, l.RemainingBalance,
                   l.StartMonth,
                   (SELECT MAX(s.DueMonth) FROM dbo.LoanRepaymentSchedules s
                    WHERE s.LoanId = l.Id AND s.Status IN ('Scheduled', 'Paid')) AS CompletionMonth,
                   CASE WHEN l.Status = 'Active' AND EXISTS (
                            SELECT 1 FROM dbo.LoanRepaymentSchedules s
                            WHERE s.LoanId = l.Id AND s.Status = 'Paused'
                              AND s.DueMonth >= DATEFROMPARTS(YEAR(GETDATE()), MONTH(GETDATE()), 1))
                        THEN 'Paused' ELSE l.Status END AS Status,
                   l.Reason, l.RequestedBy, l.RequestedAt, l.DecidedBy, l.DecisionComment, l.ClosingNote
            FROM dbo.StaffLoans l
            INNER JOIN dbo.LoanTypes t ON t.Id = l.LoanTypeId
            LEFT JOIN dbo.PayrollEmployees e
                ON e.CompanyID = l.CompanyID AND e.DivisionID = l.DivisionID
               AND e.DepartmentID = l.DepartmentID AND e.EmployeeID = l.EmployeeID
            WHERE {LoanInTenant}
              AND (@Id IS NULL OR l.Id = @Id)
              AND (@ForUser IS NULL OR l.EmployeeID = @ForUser OR l.RequestedBy = @ForUser)
              AND (@Status IS NULL OR l.Status = @Status)
            ORDER BY l.Id DESC
            """, For(tenant, new { Id = id, ForUser = forUser, Status = status }))).ToList();
    }

    public async Task<IReadOnlyList<LoanInstallment>> GetScheduleAsync(int loanId)
    {
        using var connection = _factory.Create();

        return (await connection.QueryAsync<LoanInstallment>("""
            SELECT Id, InstallmentNo, DueMonth, Principal, Interest, Amount, Status
            FROM dbo.LoanRepaymentSchedules WHERE LoanId = @LoanId
            ORDER BY DueMonth, InstallmentNo
            """, new { LoanId = loanId })).ToList();
    }

    public async Task<int?> CreateAsync(Tenant tenant, StaffLoan loan, IReadOnlyList<LoanInstallment> schedule)
    {
        using var connection = _factory.Create();
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();

        var id = await connection.ExecuteScalarAsync<int?>($"""
            INSERT INTO dbo.StaffLoans
                (CompanyID, DivisionID, DepartmentID, EmployeeID, LoanTypeId, Principal, InterestRate, Interest,
                 TotalRepayable, TenureMonths, MonthlyInstallment, AmountPaid, RemainingBalance, StartMonth, Status,
                 Reason, RequestedBy, RequestedAt)
            SELECT @CompanyId, @DivisionId, @DepartmentId, @EmployeeId, @LoanTypeId, @Principal, @InterestRate, @Interest,
                   @TotalRepayable, @TenureMonths, @MonthlyInstallment, 0, @TotalRepayable, @StartMonth,
                   'PendingApproval', @Reason, @RequestedBy, GETDATE()
            WHERE NOT EXISTS (SELECT 1 FROM dbo.StaffLoans WITH (UPDLOCK, HOLDLOCK)
                              WHERE {InTenant} AND EmployeeID = @EmployeeId AND Status = 'PendingApproval');
            SELECT CAST(CASE WHEN @@ROWCOUNT = 0 THEN NULL ELSE SCOPE_IDENTITY() END AS int);
            """, For(tenant, new
        {
            loan.EmployeeId, loan.LoanTypeId, loan.Principal, loan.InterestRate, loan.Interest, loan.TotalRepayable,
            loan.TenureMonths, loan.MonthlyInstallment, loan.StartMonth, loan.Reason, loan.RequestedBy
        }), transaction);
        if (id is null)
            return null;

        await connection.ExecuteAsync("""
            INSERT INTO dbo.LoanRepaymentSchedules
                (LoanId, InstallmentNo, DueMonth, Principal, Interest, Amount, Status)
            VALUES (@LoanId, @InstallmentNo, @DueMonth, @Principal, @Interest, @Amount, 'Scheduled')
            """, schedule.Select(s => new
        {
            LoanId = id, s.InstallmentNo, s.DueMonth, s.Principal, s.Interest, s.Amount
        }), transaction);

        transaction.Commit();
        return id;
    }

    public async Task<bool> ApproveAsync(Tenant tenant, int id, string user, string? comment, DateTime startMonth)
    {
        using var connection = _factory.Create();

        return await connection.ExecuteScalarAsync<int>($"""
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            DECLARE @Old date;
            SELECT @Old = StartMonth FROM dbo.StaffLoans WITH (UPDLOCK)
            WHERE {InTenant} AND Id = @Id AND Status = 'PendingApproval';

            IF @Old IS NOT NULL
            BEGIN
                UPDATE dbo.StaffLoans
                SET Status = 'Active', StartMonth = @Start, DecidedBy = @User, DecidedAt = GETDATE(),
                    DecisionComment = @Comment
                WHERE Id = @Id;
                UPDATE dbo.LoanRepaymentSchedules
                SET DueMonth = DATEADD(month, DATEDIFF(month, @Old, @Start), DueMonth)
                WHERE LoanId = @Id;
            END
            COMMIT;
            SELECT CASE WHEN @Old IS NULL THEN 0 ELSE 1 END;
            """, For(tenant, new { Id = id, User = user, Comment = comment, Start = startMonth })) == 1;
    }

    public async Task<bool> CloseRequestAsync(Tenant tenant, int id, string status, string user, string? comment)
    {
        using var connection = _factory.Create();

        return await connection.ExecuteScalarAsync<int>($"""
            UPDATE dbo.StaffLoans
            SET Status = @Status, DecidedBy = @User, DecidedAt = GETDATE(), DecisionComment = @Comment
            WHERE {InTenant} AND Id = @Id AND Status = 'PendingApproval';
            DECLARE @Closed int = @@ROWCOUNT;
            IF @Closed = 1
                UPDATE dbo.LoanRepaymentSchedules SET Status = 'Cancelled' WHERE LoanId = @Id;
            SELECT @Closed;
            """, For(tenant, new { Id = id, Status = status, User = user, Comment = comment })) == 1;
    }

    public async Task<bool> PauseAsync(Tenant tenant, int id, DateTime month, string user)
    {
        using var connection = _factory.Create();

        return await connection.ExecuteScalarAsync<int>($"""
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            DECLARE @Found int = (
                SELECT COUNT(1) FROM dbo.LoanRepaymentSchedules s WITH (UPDLOCK)
                INNER JOIN dbo.StaffLoans l ON l.Id = s.LoanId
                WHERE {LoanInTenant} AND l.Id = @Id AND l.Status = 'Active'
                  AND s.Status = 'Scheduled' AND s.DueMonth = @Month);

            IF @Found > 0
            BEGIN
                UPDATE dbo.LoanRepaymentSchedules SET DueMonth = DATEADD(month, 1, DueMonth)
                WHERE LoanId = @Id AND Status = 'Scheduled' AND DueMonth >= @Month;
                INSERT INTO dbo.LoanRepaymentSchedules
                    (LoanId, InstallmentNo, DueMonth, Principal, Interest, Amount, Status, Note)
                VALUES (@Id, 0, @Month, 0, 0, 0, 'Paused', @User);
            END
            COMMIT;
            SELECT @Found;
            """, For(tenant, new { Id = id, Month = month, User = user })) > 0;
    }

    public async Task<bool> PayOffAsync(Tenant tenant, int id, string note)
    {
        using var connection = _factory.Create();

        return await connection.ExecuteScalarAsync<int>($"""
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            UPDATE dbo.StaffLoans
            SET Status = 'Completed', AmountPaid = TotalRepayable, RemainingBalance = 0, ClosedAt = GETDATE(),
                ClosingNote = @Note
            WHERE {InTenant} AND Id = @Id AND Status = 'Active';
            DECLARE @Closed int = @@ROWCOUNT;
            IF @Closed = 1
                UPDATE dbo.LoanRepaymentSchedules SET Status = 'Settled', PaidAt = GETDATE()
                WHERE LoanId = @Id AND Status = 'Scheduled';
            COMMIT;
            SELECT @Closed;
            """, For(tenant, new { Id = id, Note = note })) == 1;
    }

    public async Task<IReadOnlyList<DueInstallment>> GetDueAsync(Tenant tenant, DateTime month)
    {
        using var connection = _factory.Create();

        // One instalment per loan a month: the earliest still owed. Missed months never pile up on one payslip.
        return (await connection.QueryAsync<DueInstallment>($"""
            SELECT s.Id AS ScheduleId, l.EmployeeID AS EmployeeId, t.Name AS LoanType, s.Amount
            FROM dbo.StaffLoans l
            INNER JOIN dbo.LoanTypes t ON t.Id = l.LoanTypeId
            CROSS APPLY (SELECT TOP 1 x.Id, x.Amount FROM dbo.LoanRepaymentSchedules x
                         WHERE x.LoanId = l.Id AND x.Status = 'Scheduled' AND x.DueMonth <= @Month
                         ORDER BY x.DueMonth, x.InstallmentNo) s
            WHERE {LoanInTenant} AND l.Status = 'Active'
            ORDER BY l.Id
            """, For(tenant, new { Month = month }))).ToList();
    }

    public async Task<bool> HasRunAsync(Tenant tenant, DateTime month, params string[] statuses)
    {
        using var connection = _factory.Create();

        return await connection.ExecuteScalarAsync<int>($"""
            SELECT COUNT(1) FROM dbo.PayrollRuns WHERE {InTenant} AND PeriodMonth = @Month AND Status IN @Statuses
            """, For(tenant, new { Month = month, Statuses = statuses })) > 0;
    }

    public async Task<bool> HasSubmittedRunAsync(Tenant tenant, string employeeId, DateTime fromMonth)
    {
        using var connection = _factory.Create();

        return await connection.ExecuteScalarAsync<int>("""
            SELECT COUNT(1) FROM dbo.PayrollRuns r
            INNER JOIN dbo.PayrollRunEmployees e ON e.RunId = r.Id
            WHERE r.CompanyID = @CompanyId AND r.DivisionID = @DivisionId AND r.DepartmentID = @DepartmentId
              AND r.Status = 'Submitted' AND r.PeriodMonth >= @Month AND e.EmployeeID = @EmployeeId
            """, For(tenant, new { EmployeeId = employeeId, Month = fromMonth })) > 0;
    }

    /// <summary>
    /// Marks the instalments on an approved payroll as paid, inside the approval's own transaction, so a payslip
    /// and its loan balance can never disagree. Throws when a loan has changed since the run was calculated.
    /// </summary>
    internal static async Task ApplyDeductionsAsync(
        SqlConnection connection, SqlTransaction transaction, int runId, DateTime month,
        IReadOnlyList<LoanDeduction> deductions)
    {
        foreach (var deduction in deductions)
        {
            var applied = await connection.ExecuteScalarAsync<int>("""
                DECLARE @Paid TABLE (LoanId int);

                UPDATE s SET Status = 'Paid', PaidRunId = @RunId, PaidAt = GETDATE()
                OUTPUT inserted.LoanId INTO @Paid
                FROM dbo.LoanRepaymentSchedules s
                INNER JOIN dbo.StaffLoans l ON l.Id = s.LoanId
                WHERE s.Id = @ScheduleId AND s.Status = 'Scheduled' AND s.Amount = @Amount AND l.Status = 'Active';

                UPDATE l SET AmountPaid = l.AmountPaid + @Amount, RemainingBalance = l.RemainingBalance - @Amount,
                       Status = CASE WHEN l.RemainingBalance - @Amount <= 0 THEN 'Completed' ELSE l.Status END,
                       ClosedAt = CASE WHEN l.RemainingBalance - @Amount <= 0 THEN GETDATE() END
                FROM dbo.StaffLoans l INNER JOIN @Paid p ON p.LoanId = l.Id;

                -- Anything still overdue moves on, keeping one instalment a month.
                UPDATE s SET DueMonth = DATEADD(month, DATEDIFF(month, o.First, @Month) + 1, s.DueMonth)
                FROM dbo.LoanRepaymentSchedules s
                INNER JOIN @Paid p ON p.LoanId = s.LoanId
                CROSS APPLY (SELECT MIN(x.DueMonth) AS First FROM dbo.LoanRepaymentSchedules x
                             WHERE x.LoanId = s.LoanId AND x.Status = 'Scheduled') o
                WHERE s.Status = 'Scheduled' AND o.First <= @Month;

                SELECT COUNT(1) FROM @Paid;
                """, new { deduction.ScheduleId, deduction.Amount, RunId = runId, Month = month }, transaction);

            if (applied != 1)
                throw new ArgumentException("A loan on this run has changed since it was calculated. Reject it and recalculate.");
        }
    }

    private static DynamicParameters For(Tenant tenant, object? extra = null)
    {
        var parameters = new DynamicParameters(extra);
        parameters.Add("CompanyId", tenant.CompanyId);
        parameters.Add("DivisionId", tenant.DivisionId);
        parameters.Add("DepartmentId", tenant.DepartmentId);
        return parameters;
    }
}
