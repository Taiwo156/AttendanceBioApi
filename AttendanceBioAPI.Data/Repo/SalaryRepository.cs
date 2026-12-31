using AttendanceBioApi.Data.Database;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using Dapper;

namespace AttendanceBioAPI.Data.Repo;

/// <summary>
/// Components live in PayrollHRPayrollPayType, employee amounts in PayrollHRPayrollPayFile and
/// salary structures in PayrollHRPayrollGroupHeader/Detail. PayrollEmployees is only read.
/// </summary>
public class SalaryRepository : ISalaryRepository
{
    private const string InTenant =
        "CompanyID = @CompanyId AND DivisionID = @DivisionId AND DepartmentID = @DepartmentId";

    private readonly ISqlConnectionFactory _factory;

    public SalaryRepository(ISqlConnectionFactory factory) => _factory = factory;

    private static DynamicParameters For(Tenant tenant, object? extra = null)
    {
        var parameters = new DynamicParameters(extra);
        parameters.Add("CompanyId", tenant.CompanyId);
        parameters.Add("DivisionId", tenant.DivisionId);
        parameters.Add("DepartmentId", tenant.DepartmentId);
        return parameters;
    }

    private async Task<IReadOnlyList<T>> QueryAsync<T>(string sql, DynamicParameters parameters)
    {
        using var connection = _factory.Create();
        return (await connection.QueryAsync<T>(sql, parameters)).ToList();
    }

    public async Task<string?> GetRulesJsonAsync(Tenant tenant)
    {
        using var connection = _factory.Create();
        return await connection.ExecuteScalarAsync<string?>(
            $"SELECT RulesJson FROM dbo.PayrollRuleSets WHERE {InTenant}", For(tenant));
    }

    public async Task SaveRulesJsonAsync(Tenant tenant, string json, string user)
    {
        using var connection = _factory.Create();
        await connection.ExecuteAsync($"""
            UPDATE dbo.PayrollRuleSets SET RulesJson = @Json, UpdatedBy = @User, UpdatedAt = GETDATE() WHERE {InTenant};
            IF @@ROWCOUNT = 0
                INSERT INTO dbo.PayrollRuleSets (CompanyID, DivisionID, DepartmentID, RulesJson, UpdatedBy, UpdatedAt)
                VALUES (@CompanyId, @DivisionId, @DepartmentId, @Json, @User, GETDATE());
            """, For(tenant, new { Json = json, User = user }));
    }

    public Task<IReadOnlyList<PayComponent>> GetComponentsAsync(Tenant tenant) => QueryAsync<PayComponent>($"""
        SELECT PayTypeID AS Code, PayTypeDescription AS Name,
               CASE WHEN AttrDescription = 'D' THEN 'D' ELSE 'P' END AS Kind
        FROM dbo.PayrollHRPayrollPayType
        WHERE {InTenant}
        ORDER BY Kind DESC, ISNULL(SortOrder, 999), PayTypeID
        """, For(tenant));

    public async Task<bool> AddComponentAsync(Tenant tenant, PayComponent component)
    {
        using var connection = _factory.Create();
        return await connection.ExecuteScalarAsync<int>($"""
            INSERT INTO dbo.PayrollHRPayrollPayType
                (CompanyID, DivisionID, DepartmentID, PayTypeID, PayTypeDescription, AttrDescription,
                 OperatorID, ConversionFactor, StatusID)
            SELECT @CompanyId, @DivisionId, @DepartmentId, @Code, @Name, @Kind,
                   CASE WHEN @Kind = 'D' THEN '-' ELSE '*' END, 1, 'VOLUNTARY'
            WHERE NOT EXISTS (SELECT 1 FROM dbo.PayrollHRPayrollPayType WHERE {InTenant} AND PayTypeID = @Code);
            SELECT @@ROWCOUNT;
            """, For(tenant, new { component.Code, component.Name, component.Kind })) > 0;
    }

    public Task<IReadOnlyList<SalaryEmployee>> GetEmployeesAsync(Tenant tenant, string? employeeId = null) =>
        QueryAsync<SalaryEmployee>($"""
            SELECT EmployeeID AS EmployeeId,
                   COALESCE(NULLIF(LTRIM(RTRIM(EmployeeName)), ''),
                            NULLIF(LTRIM(RTRIM(ISNULL(EmployeeFirstname, '') + ' ' + ISNULL(EmployeeOthername, ''))), ''),
                            EmployeeID) AS Name,
                   Department, HireDate
            FROM dbo.PayrollEmployees
            WHERE {InTenant} AND ISNULL(ActiveYN, 1) = 1
              AND (@EmployeeId IS NULL OR EmployeeID = @EmployeeId)
            ORDER BY Name
            """, For(tenant, new { EmployeeId = employeeId }));

    public Task<IReadOnlyList<SalaryElement>> GetElementsAsync(Tenant tenant, string? employeeId = null) =>
        QueryAsync<SalaryElement>($"""
            SELECT EmployeeID AS EmployeeId, PayTypeID AS Code,
                   CASE WHEN AttrID = 'D' THEN 'D' ELSE 'P' END AS Kind,
                   CAST(ROUND(ISNULL(Amount, 0), 2) AS decimal(19, 2)) AS Amount
            FROM dbo.PayrollHRPayrollPayFile
            WHERE {InTenant} AND ISNULL(ActiveYN, 0) = 1
              AND (@EmployeeId IS NULL OR EmployeeID = @EmployeeId)
            """, For(tenant, new { EmployeeId = employeeId }));

    public Task<IReadOnlyList<SalaryProfileRow>> GetProfilesAsync(Tenant tenant, string? employeeId = null) =>
        QueryAsync<SalaryProfileRow>($"""
            SELECT EmployeeID AS EmployeeId, AnnualRent, PensionEnabled, NhfEnabled, VoluntaryPension, Nhis,
                   LifeAssurance, MortgageInterest
            FROM dbo.PayrollTaxProfiles
            WHERE {InTenant} AND (@EmployeeId IS NULL OR EmployeeID = @EmployeeId)
            """, For(tenant, new { EmployeeId = employeeId }));

    public Task<IReadOnlyList<SalaryHistoryEntry>> GetHistoryAsync(Tenant tenant, string employeeId) =>
        QueryAsync<SalaryHistoryEntry>($"""
            SELECT TOP 50 Id, ChangedAt, ChangedBy, GrossPay, NetPay, Note, Status, DecidedBy, DecisionComment
            FROM dbo.PayrollSalaryHistory
            WHERE {InTenant} AND EmployeeID = @EmployeeId
            ORDER BY Id DESC
            """, For(tenant, new { EmployeeId = employeeId }));

    public async Task<bool> SaveSalaryAsync(
        Tenant tenant, string employeeId, IReadOnlyList<SalaryElement> elements, IReadOnlyList<PayComponent> components,
        IReadOnlySet<string> taxableCodes, IReadOnlyCollection<string> keepCodes, string currency,
        SalaryProfileRow profile, SalaryHistoryEntry history, int pendingId)
    {
        using var connection = _factory.Create();
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();

        // Claimed first, so a change can only ever be applied once.
        if (await connection.ExecuteScalarAsync<int>($"""
                UPDATE dbo.PayrollSalaryHistory
                SET Status = 'Approved', DecidedBy = @DecidedBy, DecidedAt = GETDATE(), DecisionComment = @Comment
                WHERE {InTenant} AND Id = @Id AND Status = 'Pending';
                SELECT @@ROWCOUNT;
                """, For(tenant, new { Id = pendingId, history.DecidedBy, Comment = history.DecisionComment }), transaction) == 0)
            return false;

        var saved = elements.Select(e => e.Code).Concat(keepCodes).ToArray();

        // Removed components are switched off, not deleted, so the record of them stays.
        await connection.ExecuteAsync($"""
            UPDATE dbo.PayrollHRPayrollPayFile SET ActiveYN = 0
            WHERE {InTenant} AND EmployeeID = @EmployeeId AND PayTypeID NOT IN @Saved
            """, For(tenant, new { EmployeeId = employeeId, Saved = saved }), transaction);

        foreach (var element in elements)
        {
            var name = components.First(c => string.Equals(c.Code, element.Code, StringComparison.OrdinalIgnoreCase)).Name;

            await connection.ExecuteAsync($"""
                UPDATE dbo.PayrollHRPayrollPayFile
                SET Amount = @Amount, AttrID = @Kind, ActiveYN = 1, Taxable = @Taxable, OnPayroll = 1,
                    Tran_Date = GETDATE(), CurrencyID = @Currency
                WHERE {InTenant} AND EmployeeID = @EmployeeId AND PayTypeID = @Code;
                IF @@ROWCOUNT = 0
                    INSERT INTO dbo.PayrollHRPayrollPayFile
                        (CompanyID, DivisionID, DepartmentID, EmployeeID, PayTypeID, PayTypeDescription, AttrID,
                         Tran_Date, Amount, ActiveYN, Taxable, Porate, PayTypeBalance, OnPayroll, CurrencyID,
                         CurrencyExchangeRate)
                    VALUES
                        (@CompanyId, @DivisionId, @DepartmentId, @EmployeeId, @Code, @Name, @Kind,
                         GETDATE(), @Amount, 1, @Taxable, 1, 0, 1, @Currency, 1);
                """,
                For(tenant, new
                {
                    EmployeeId = employeeId, element.Code, element.Kind, element.Amount,
                    Name = name is { Length: > 72 } ? name[..72] : name,
                    Taxable = element.Kind == "P" && taxableCodes.Contains(element.Code),
                    Currency = currency
                }), transaction);
        }

        var values = new DynamicParameters(profile);
        values.AddDynamicParams(new
        {
            tenant.CompanyId, tenant.DivisionId, tenant.DepartmentId, EmployeeId = employeeId,
            history.ChangedBy
        });

        await connection.ExecuteAsync($"""
            UPDATE dbo.PayrollTaxProfiles
            SET AnnualRent = @AnnualRent, PensionEnabled = @PensionEnabled, NhfEnabled = @NhfEnabled,
                VoluntaryPension = @VoluntaryPension, Nhis = @Nhis, LifeAssurance = @LifeAssurance,
                MortgageInterest = @MortgageInterest, UpdatedBy = @ChangedBy, UpdatedAt = GETDATE()
            WHERE {InTenant} AND EmployeeID = @EmployeeId;
            IF @@ROWCOUNT = 0
                INSERT INTO dbo.PayrollTaxProfiles
                    (CompanyID, DivisionID, DepartmentID, EmployeeID, AnnualRent, PensionEnabled, NhfEnabled,
                     VoluntaryPension, Nhis, LifeAssurance, MortgageInterest, UpdatedBy, UpdatedAt)
                VALUES
                    (@CompanyId, @DivisionId, @DepartmentId, @EmployeeId, @AnnualRent, @PensionEnabled, @NhfEnabled,
                     @VoluntaryPension, @Nhis, @LifeAssurance, @MortgageInterest, @ChangedBy, GETDATE());
            """, values, transaction);

        transaction.Commit();
        return true;
    }

    public async Task<int?> SubmitChangeAsync(Tenant tenant, string employeeId, SalaryHistoryEntry entry, string snapshotJson)
    {
        using var connection = _factory.Create();

        return await connection.ExecuteScalarAsync<int?>($"""
            INSERT INTO dbo.PayrollSalaryHistory
                (CompanyID, DivisionID, DepartmentID, EmployeeID, ChangedAt, ChangedBy, GrossPay, NetPay, Note,
                 SnapshotJson, Status)
            SELECT @CompanyId, @DivisionId, @DepartmentId, @EmployeeId, GETDATE(), @ChangedBy, @GrossPay, @NetPay, @Note,
                   @Snapshot, 'Pending'
            WHERE NOT EXISTS (SELECT 1 FROM dbo.PayrollSalaryHistory WITH (UPDLOCK, HOLDLOCK)
                              WHERE {InTenant} AND EmployeeID = @EmployeeId AND Status = 'Pending');
            SELECT CAST(CASE WHEN @@ROWCOUNT = 0 THEN NULL ELSE SCOPE_IDENTITY() END AS int);
            """,
            For(tenant, new
            {
                EmployeeId = employeeId, entry.ChangedBy, entry.GrossPay, entry.NetPay, entry.Note, Snapshot = snapshotJson
            }));
    }

    public Task<IReadOnlyList<SalaryChangeRow>> GetPendingChangesAsync(Tenant tenant, string? employeeId = null, int? id = null) =>
        QueryAsync<SalaryChangeRow>($"""
            SELECT Id, EmployeeID AS EmployeeId, ChangedAt, ChangedBy, GrossPay, NetPay, Note, SnapshotJson
            FROM dbo.PayrollSalaryHistory
            WHERE {InTenant} AND Status = 'Pending'
              AND (@EmployeeId IS NULL OR EmployeeID = @EmployeeId) AND (@Id IS NULL OR Id = @Id)
            ORDER BY Id
            """, For(tenant, new { EmployeeId = employeeId, Id = id }));

    public async Task<bool> CloseChangeAsync(Tenant tenant, int id, string status, string decidedBy, string? comment)
    {
        using var connection = _factory.Create();

        return await connection.ExecuteScalarAsync<int>($"""
            UPDATE dbo.PayrollSalaryHistory
            SET Status = @Status, DecidedBy = @DecidedBy, DecidedAt = GETDATE(), DecisionComment = @Comment
            WHERE {InTenant} AND Id = @Id AND Status = 'Pending';
            SELECT @@ROWCOUNT;
            """, For(tenant, new { Id = id, Status = status, DecidedBy = decidedBy, Comment = comment })) > 0;
    }

    public Task<IReadOnlyList<SalaryRejection>> GetLatestRejectionsAsync(Tenant tenant) => QueryAsync<SalaryRejection>($"""
        SELECT EmployeeID AS EmployeeId, DecidedBy, DecisionComment
        FROM (SELECT *, ROW_NUMBER() OVER (PARTITION BY EmployeeID ORDER BY Id DESC) AS Latest
              FROM dbo.PayrollSalaryHistory
              WHERE {InTenant} AND ISNULL(Status, '') <> 'Cancelled') h
        WHERE Latest = 1 AND Status = 'Rejected'
        """, For(tenant));

    public Task<IReadOnlyList<SalaryStructureRow>> GetStructuresAsync(Tenant tenant) => QueryAsync<SalaryStructureRow>("""
        SELECT h.GroupID AS StructureId, h.GroupDescription AS Name, d.PayTypeID AS Code, d.BasisID AS Basis,
               CAST(d.Rate AS decimal(9, 4)) AS [Percent], CAST(d.Value AS decimal(19, 2)) AS Amount
        FROM dbo.PayrollHRPayrollGroupHeader h
        INNER JOIN dbo.PayrollHRPayrollGroupDetail d
            ON d.CompanyID = h.CompanyID AND d.DivisionID = h.DivisionID
           AND d.DepartmentID = h.DepartmentID AND d.GroupID = h.GroupID
        WHERE h.CompanyID = @CompanyId AND h.DivisionID = @DivisionId AND h.DepartmentID = @DepartmentId
          AND d.AttrID = 'P'
        ORDER BY h.GroupID, d.GroupDetailID
        """, For(tenant));

    public async Task SaveStructureAsync(
        Tenant tenant, string id, string name, IReadOnlyList<SalaryStructureRow> lines, IReadOnlySet<string> taxableCodes)
    {
        using var connection = _factory.Create();
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();

        await connection.ExecuteAsync($"""
            UPDATE dbo.PayrollHRPayrollGroupHeader SET GroupDescription = @Name WHERE {InTenant} AND GroupID = @Id;
            IF @@ROWCOUNT = 0
                INSERT INTO dbo.PayrollHRPayrollGroupHeader
                    (CompanyID, DivisionID, DepartmentID, GroupID, GroupDescription, Frequency)
                VALUES (@CompanyId, @DivisionId, @DepartmentId, @Id, @Name, 1);
            DELETE FROM dbo.PayrollHRPayrollGroupDetail WHERE {InTenant} AND GroupID = @Id;
            """, For(tenant, new { Id = id, Name = name }), transaction);

        foreach (var line in lines)
        {
            await connection.ExecuteAsync("""
                INSERT INTO dbo.PayrollHRPayrollGroupDetail
                    (CompanyID, DivisionID, DepartmentID, GroupID, PayTypeID, BasisID, AttrID, Rate, Taxable, ActiveYN)
                VALUES
                    (@CompanyId, @DivisionId, @DepartmentId, @Id, @Code, 'PERCENT', 'P', @Percent, @Taxable, 1)
                """,
                For(tenant, new { Id = id, line.Code, line.Percent, Taxable = taxableCodes.Contains(line.Code) }),
                transaction);
        }

        transaction.Commit();
    }

    public async Task DeleteStructureAsync(Tenant tenant, string id)
    {
        using var connection = _factory.Create();
        await connection.ExecuteAsync($"""
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            DELETE FROM dbo.PayrollHRPayrollGroupDetail WHERE {InTenant} AND GroupID = @Id;
            DELETE FROM dbo.PayrollHRPayrollGroupHeader WHERE {InTenant} AND GroupID = @Id;
            COMMIT;
            """, For(tenant, new { Id = id }));
    }
}
