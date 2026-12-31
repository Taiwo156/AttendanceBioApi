using AttendanceBioApi.Data.Database;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using Dapper;

namespace AttendanceBioAPI.Data.Repo;

public class PayrollRunRepository : IPayrollRunRepository
{
    private const string InTenant =
        "CompanyID = @CompanyId AND DivisionID = @DivisionId AND DepartmentID = @DepartmentId";

    private const string InMonth = "{0} >= @Month AND {0} < DATEADD(month, 1, @Month)";

    private readonly ISqlConnectionFactory _factory;

    public PayrollRunRepository(ISqlConnectionFactory factory) => _factory = factory;

    private static DynamicParameters For(Tenant tenant, object? extra = null)
    {
        var parameters = new DynamicParameters(extra);
        parameters.Add("CompanyId", tenant.CompanyId);
        parameters.Add("DivisionId", tenant.DivisionId);
        parameters.Add("DepartmentId", tenant.DepartmentId);
        return parameters;
    }

    public async Task<IReadOnlyList<PayrollRunRow>> GetRunsAsync(Tenant tenant, int? id = null)
    {
        using var connection = _factory.Create();

        return (await connection.QueryAsync<PayrollRunRow>("""
            SELECT r.Id, r.PeriodMonth, r.Status, r.Preparers, r.CalculatedAt, r.SubmittedBy, r.SubmittedAt, r.ApprovedBy,
                   r.ApprovedAt, r.DecisionComment,
                   COUNT(e.EmployeeID) AS Employees,
                   ISNULL(SUM(e.GrossPay), 0) AS GrossPay, ISNULL(SUM(e.Paye), 0) AS Paye,
                   ISNULL(SUM(e.NetPay), 0) AS NetPay, ISNULL(SUM(e.EmployerCost), 0) AS EmployerCost
            FROM dbo.PayrollRuns r
            LEFT JOIN dbo.PayrollRunEmployees e ON e.RunId = r.Id
            WHERE r.CompanyID = @CompanyId AND r.DivisionID = @DivisionId AND r.DepartmentID = @DepartmentId
              AND (@Id IS NULL OR r.Id = @Id)
            GROUP BY r.Id, r.PeriodMonth, r.Status, r.Preparers, r.CalculatedAt, r.SubmittedBy, r.SubmittedAt, r.ApprovedBy,
                     r.ApprovedAt, r.DecisionComment
            ORDER BY r.PeriodMonth DESC
            """, For(tenant, new { Id = id }))).ToList();
    }

    public async Task<IReadOnlyList<ApprovedSlipRow>> GetApprovedSlipsAsync(
        Tenant tenant, string? employeeId = null, int? runId = null)
    {
        using var connection = _factory.Create();

        return (await connection.QueryAsync<ApprovedSlipRow>("""
            SELECT r.Id AS RunId, r.PeriodMonth, r.ApprovedAt, e.EmployeeID AS EmployeeId, e.EmployeeName,
                   e.Department, e.GrossPay, e.NetPay, e.PayslipJson
            FROM dbo.PayrollRuns r
            INNER JOIN dbo.PayrollRunEmployees e ON e.RunId = r.Id
            WHERE r.CompanyID = @CompanyId AND r.DivisionID = @DivisionId AND r.DepartmentID = @DepartmentId
              AND r.Status = 'Approved'
              AND (@EmployeeId IS NULL OR e.EmployeeID = @EmployeeId) AND (@RunId IS NULL OR r.Id = @RunId)
            ORDER BY r.PeriodMonth DESC, e.EmployeeName
            """, For(tenant, new { EmployeeId = employeeId, RunId = runId }))).ToList();
    }

    public async Task<IReadOnlyList<StaffPayDetails>> GetStaffPayDetailsAsync(Tenant tenant)
    {
        using var connection = _factory.Create();

        return (await connection.QueryAsync<StaffPayDetails>($"""
            SELECT e.EmployeeID AS EmployeeId, e.DesignationID AS Designation, e.BranchCode AS Branch,
                   e.BankID AS BankName, e.AccountNo, e.BnkSortCode AS SortCode,
                   ISNULL(pfa.PFADescription, e.PFAID) AS PfaName, e.PFANo AS RsaPin, e.Tax_Number AS Tin,
                   COALESCE(NULLIF(e.StatePAYE, ''), e.StateID) AS TaxState, d.AccountName, d.NhfNumber
            FROM dbo.PayrollEmployees e
            OUTER APPLY (SELECT TOP 1 p.PFADescription FROM dbo.PayrollHRPayrollPFA p
                         WHERE p.CompanyID = e.CompanyID AND p.DivisionID = e.DivisionID
                           AND p.DepartmentID = e.DepartmentID AND p.PFAID = e.PFAID) pfa
            OUTER APPLY (SELECT TOP 1 x.AccountName, x.NhfNumber FROM dbo.PayrollPaymentDetails x
                         WHERE x.CompanyID = e.CompanyID AND x.DivisionID = e.DivisionID
                           AND x.DepartmentID = e.DepartmentID AND x.EmployeeID = e.EmployeeID) d
            WHERE e.CompanyID = @CompanyId AND e.DivisionID = @DivisionId AND e.DepartmentID = @DepartmentId
            """, For(tenant))).ToList();
    }

    public async Task<CompanyLetterhead?> GetLetterheadAsync(Tenant tenant)
    {
        using var connection = _factory.Create();

        return await connection.QueryFirstOrDefaultAsync<CompanyLetterhead>($"""
            SELECT CompanyName AS Name, CompanyAddress1 AS Address1, CompanyAddress2 AS Address2,
                   CompanyCity AS City, CompanyState AS State
            FROM dbo.Companies
            WHERE {InTenant}
            """, For(tenant));
    }

    private static string OtherPayrollSql => $"""
        SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.PayrollHRPayrollYearPayFile
                                 WHERE {InTenant} AND {string.Format(InMonth, "Tran_Date")})
                      OR EXISTS (SELECT 1 FROM dbo.PayrollHRPayrollPeriod
                                 WHERE {InTenant} AND {string.Format(InMonth, "Period")}
                                   AND (ISNULL(Generated, 0) = 1 OR ISNULL(Approved, 0) = 1))
               THEN 1 ELSE 0 END
        """;

    public async Task<bool> MonthHasOtherPayrollAsync(Tenant tenant, DateTime month)
    {
        using var connection = _factory.Create();
        return await connection.ExecuteScalarAsync<int>(OtherPayrollSql, For(tenant, new { Month = month })) == 1;
    }

    public async Task<int?> CreateRunAsync(Tenant tenant, DateTime month)
    {
        using var connection = _factory.Create();

        return await connection.ExecuteScalarAsync<int?>($"""
            INSERT INTO dbo.PayrollRuns (CompanyID, DivisionID, DepartmentID, PeriodMonth, Status)
            SELECT @CompanyId, @DivisionId, @DepartmentId, @Month, 'Draft'
            WHERE NOT EXISTS (SELECT 1 FROM dbo.PayrollRuns WITH (UPDLOCK, HOLDLOCK)
                              WHERE {InTenant} AND PeriodMonth = @Month);
            SELECT CAST(CASE WHEN @@ROWCOUNT = 0 THEN NULL ELSE SCOPE_IDENTITY() END AS int);
            """, For(tenant, new { Month = month }));
    }

    private async Task<bool> ChangeAsync(Tenant tenant, string sql, object values)
    {
        using var connection = _factory.Create();
        return await connection.ExecuteScalarAsync<int>(sql + "; SELECT @@ROWCOUNT;", For(tenant, values)) > 0;
    }

    public Task<bool> DeleteDraftAsync(Tenant tenant, int id) => ChangeAsync(tenant,
        $"DELETE FROM dbo.PayrollRuns WHERE {InTenant} AND Id = @Id AND Status = 'Draft'", new { Id = id });

    public Task<bool> SubmitAsync(Tenant tenant, int id, string user) => ChangeAsync(tenant, $"""
        UPDATE dbo.PayrollRuns
        SET Status = 'Submitted', SubmittedBy = @User, SubmittedAt = GETDATE(), DecisionComment = NULL
        WHERE {InTenant} AND Id = @Id AND Status = 'Draft'
        """, new { Id = id, User = user });

    public Task<bool> ReturnToDraftAsync(Tenant tenant, int id, string? comment) => ChangeAsync(tenant, $"""
        UPDATE dbo.PayrollRuns
        SET Status = 'Draft', SubmittedBy = NULL, SubmittedAt = NULL, DecisionComment = @Comment
        WHERE {InTenant} AND Id = @Id AND Status = 'Submitted'
        """, new { Id = id, Comment = comment });

    public async Task<bool> SaveCalculationAsync(
        Tenant tenant, int id, IReadOnlyList<PayrollRunEmployeeRow> rows, string user)
    {
        using var connection = _factory.Create();
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();

        // Also locks the run, so it cannot be submitted while the payslips are being replaced.
        if (await connection.ExecuteScalarAsync<int>($"""
                UPDATE dbo.PayrollRuns SET CalculatedBy = @User, CalculatedAt = GETDATE(),
                    Preparers = CASE WHEN CHARINDEX('|' + @User + '|', ISNULL(Preparers, '')) > 0 THEN Preparers
                                     ELSE ISNULL(Preparers, '|') + @User + '|' END
                WHERE {InTenant} AND Id = @Id AND Status = 'Draft';
                SELECT @@ROWCOUNT;
                """, For(tenant, new { Id = id, User = user }), transaction) == 0)
            return false;

        await connection.ExecuteAsync("DELETE FROM dbo.PayrollRunEmployees WHERE RunId = @Id", new { Id = id }, transaction);
        await connection.ExecuteAsync("""
            INSERT INTO dbo.PayrollRunEmployees
                (RunId, EmployeeID, EmployeeName, Department, GrossPay, Paye, Deductions, NetPay, EmployerCost, PayslipJson)
            VALUES
                (@RunId, @EmployeeId, @EmployeeName, @Department, @GrossPay, @Paye, @Deductions, @NetPay, @EmployerCost, @PayslipJson)
            """, rows.Select(r => new
        {
            RunId = id, r.EmployeeId, r.EmployeeName, r.Department, r.GrossPay, r.Paye, r.Deductions, r.NetPay,
            r.EmployerCost, r.PayslipJson
        }), transaction);

        transaction.Commit();
        return true;
    }

    public async Task<IReadOnlyList<PayrollRunEmployeeRow>> GetEmployeesAsync(int runId)
    {
        using var connection = _factory.Create();

        return (await connection.QueryAsync<PayrollRunEmployeeRow>("""
            SELECT EmployeeID AS EmployeeId, EmployeeName, Department, GrossPay, Paye, Deductions, NetPay,
                   EmployerCost, PayslipJson
            FROM dbo.PayrollRunEmployees WHERE RunId = @RunId ORDER BY EmployeeName
            """, new { RunId = runId })).ToList();
    }

    public async Task<IReadOnlyList<PayrollAdjustmentRow>> GetAdjustmentsAsync(int runId)
    {
        using var connection = _factory.Create();

        return (await connection.QueryAsync<PayrollAdjustmentRow>("""
            SELECT Id, EmployeeID AS EmployeeId, Code, Kind, Amount, Note, AddedBy
            FROM dbo.PayrollRunAdjustments WHERE RunId = @RunId ORDER BY Id
            """, new { RunId = runId })).ToList();
    }

    public async Task AddAdjustmentAsync(int runId, PayrollAdjustmentRow adjustment)
    {
        using var connection = _factory.Create();

        await connection.ExecuteAsync("""
            INSERT INTO dbo.PayrollRunAdjustments (RunId, EmployeeID, Code, Kind, Amount, Note, AddedBy)
            SELECT Id, @EmployeeId, @Code, @Kind, @Amount, @Note, @AddedBy
            FROM dbo.PayrollRuns WHERE Id = @RunId AND Status = 'Draft'
            """, new
        {
            RunId = runId, adjustment.EmployeeId, adjustment.Code, adjustment.Kind, adjustment.Amount,
            adjustment.Note, adjustment.AddedBy
        });
    }

    public async Task<bool> DeleteAdjustmentAsync(int runId, int adjustmentId)
    {
        using var connection = _factory.Create();

        return await connection.ExecuteScalarAsync<int>("""
            DELETE a FROM dbo.PayrollRunAdjustments a
            INNER JOIN dbo.PayrollRuns r ON r.Id = a.RunId
            WHERE a.Id = @Id AND a.RunId = @RunId AND r.Status = 'Draft';
            SELECT @@ROWCOUNT;
            """, new { Id = adjustmentId, RunId = runId }) > 0;
    }

    public async Task<bool> ApproveAsync(
        Tenant tenant, int id, string user, string? comment, IReadOnlyList<PostedLine> lines, string currency,
        IReadOnlyList<LoanDeduction> loans)
    {
        using var connection = _factory.Create();
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();

        var month = await connection.ExecuteScalarAsync<DateTime?>($"""
            UPDATE dbo.PayrollRuns
            SET Status = 'Approved', ApprovedBy = @User, ApprovedAt = GETDATE(), DecisionComment = @Comment
            OUTPUT inserted.PeriodMonth
            WHERE {InTenant} AND Id = @Id AND Status = 'Submitted'
            """, For(tenant, new { Id = id, User = user, Comment = comment }), transaction);
        if (month is null)
            return false;

        if (await connection.ExecuteScalarAsync<int>(
                OtherPayrollSql, For(tenant, new { Month = month }), transaction) == 1)
            throw new InvalidOperationException("Payroll for this month was already posted by another system.");

        await LoanRepository.ApplyDeductionsAsync(connection, transaction, id, month.Value, loans);

        // The period keeps the date the existing payroll used, or the 25th when there is none.
        var date = await connection.ExecuteScalarAsync<DateTime?>($"""
            SELECT TOP 1 Period FROM dbo.PayrollHRPayrollPeriod
            WHERE {InTenant} AND {string.Format(InMonth, "Period")} ORDER BY Period
            """, For(tenant, new { Month = month }), transaction) ?? month.Value.AddDays(24);

        foreach (var line in lines)
        {
            await connection.ExecuteAsync($"""
                INSERT INTO dbo.PayrollHRPayrollYearPayFile
                    (CompanyID, DivisionID, DepartmentID, EmployeeID, PayTypeID, AttrID, Tran_Date, Amount,
                     PayTypeBalance, PayTypeDescription, Taxable, ActiveYN, ExactAmount, OnPayroll, CurrencyID,
                     CurrencyExchangeRate)
                SELECT @CompanyId, @DivisionId, @DepartmentId, @EmployeeId, @Code, @Kind, @Date, @Amount,
                       @Amount + ISNULL((SELECT SUM(Amount) FROM dbo.PayrollHRPayrollYearPayFile
                                         WHERE {InTenant} AND EmployeeID = @EmployeeId AND PayTypeID = @Code
                                           AND Tran_Date >= DATEFROMPARTS(YEAR(@Date), 1, 1) AND Tran_Date < @Date), 0),
                       @Name, @Taxable, 1, @Amount, 1, @Currency, 1
                """,
                For(tenant, new
                {
                    line.EmployeeId, line.Code, line.Kind, Date = date, line.Amount,
                    Name = line.Name.Length > 72 ? line.Name[..72] : line.Name, line.Taxable, Currency = currency
                }), transaction);
        }

        var gross = lines.Where(l => l.Kind == "P").Sum(l => l.Amount);
        var deductions = lines.Where(l => l.Kind == "D").Sum(l => l.Amount);

        await connection.ExecuteAsync($"""
            UPDATE dbo.PayrollHRPayrollPeriod
            SET Generated = 1, GeneratedDate = GETDATE(), Approved = 1, ApprovedBy = @User, ApprovedDate = GETDATE(),
                TotalGrossPay = @Gross, TotalGrossDeduction = @Deductions, TotalNetPay = @Gross - @Deductions
            WHERE {InTenant} AND Period = @Date;
            IF @@ROWCOUNT = 0
                INSERT INTO dbo.PayrollHRPayrollPeriod
                    (CompanyID, DivisionID, DepartmentID, Period, Description, Generated, GeneratedDate, Approved,
                     ApprovedBy, ApprovedDate, TotalGrossPay, TotalGrossDeduction, TotalNetPay)
                VALUES
                    (@CompanyId, @DivisionId, @DepartmentId, @Date, @Description, 1, GETDATE(), 1,
                     @User, GETDATE(), @Gross, @Deductions, @Gross - @Deductions);
            """,
            For(tenant, new
            {
                User = user, Date = date, Gross = gross, Deductions = deductions,
                Description = "Payroll For Period " + month.Value.ToString("MMMM, yyyy", System.Globalization.CultureInfo.InvariantCulture)
            }), transaction);

        transaction.Commit();
        return true;
    }
}
