using AttendanceBioApi.Data.Database;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using Dapper;
using Microsoft.Data.SqlClient;

namespace AttendanceBioAPI.Data.Repo;

public class PaymentDetailsRepository : IPaymentDetailsRepository
{
    private const string InTenant =
        "CompanyID = @CompanyId AND DivisionID = @DivisionId AND DepartmentID = @DepartmentId";

    private const string SameEmployee = """
        x.CompanyID = e.CompanyID AND x.DivisionID = e.DivisionID
        AND x.DepartmentID = e.DepartmentID AND x.EmployeeID = e.EmployeeID
        """;

    // A database trigger copies the whole employee row over the login on every update. The login is put
    // back as it was, so changing bank details can never change a password, role or active flag.
    private static readonly string[] LoginColumns =
    [
        "Password", "OldPassword", "PasswordChangedDate", "FirstName", "MiddleName", "Address1", "Address2",
        "Address3", "City", "State", "Country", "Phone", "Email", "Fax", "RegistrationDate", "UserGroupID",
        "RoleId", "Active", "PasswordExpires", "PasswordExpiresDate", "Signature", "LockedBy", "LockTS"
    ];

    private readonly ISqlConnectionFactory _factory;

    public PaymentDetailsRepository(ISqlConnectionFactory factory) => _factory = factory;

    public async Task<PaymentDetailsRow?> GetAsync(Tenant tenant, string employeeId)
    {
        using var connection = _factory.Create();

        return await connection.QueryFirstOrDefaultAsync<PaymentDetailsRow>($"""
            SELECT e.EmployeeID AS EmployeeId,
                   ISNULL(NULLIF(e.EmployeeName, ''), e.EmployeeID) AS EmployeeName,
                   NULLIF(NULLIF(e.BankID, 'DEFAULT'), '') AS BankName,
                   NULLIF(e.AccountNo, '') AS AccountNumber,
                   d.AccountName, d.NhfNumber,
                   ISNULL(t.AnnualRent, 0) AS AnnualRent,
                   NULLIF(e.Tax_Number, '') AS Tin,
                   NULLIF(NULLIF(ISNULL(pfa.PFADescription, e.PFAID), 'DEFAULT'), '') AS Pfa,
                   NULLIF(e.PFANo, '') AS RsaPin,
                   COALESCE(NULLIF(e.StatePAYE, ''), NULLIF(e.StateID, '')) AS TaxState
            FROM dbo.PayrollEmployees e
            OUTER APPLY (SELECT TOP 1 x.AccountName, x.NhfNumber FROM dbo.PayrollPaymentDetails x
                         WHERE {SameEmployee}) d
            OUTER APPLY (SELECT TOP 1 x.AnnualRent FROM dbo.PayrollTaxProfiles x WHERE {SameEmployee}) t
            OUTER APPLY (SELECT TOP 1 p.PFADescription FROM dbo.PayrollHRPayrollPFA p
                         WHERE p.CompanyID = e.CompanyID AND p.DivisionID = e.DivisionID
                           AND p.DepartmentID = e.DepartmentID AND p.PFAID = e.PFAID) pfa
            WHERE e.CompanyID = @CompanyId AND e.DivisionID = @DivisionId AND e.DepartmentID = @DepartmentId
              AND e.EmployeeID = @EmployeeId
            """, For(tenant, new { EmployeeId = employeeId }));
    }

    public async Task<IReadOnlyList<string>> GetPfaNamesAsync(Tenant tenant)
    {
        using var connection = _factory.Create();

        return (await connection.QueryAsync<string>($"""
            SELECT DISTINCT PFADescription FROM dbo.PayrollHRPayrollPFA
            WHERE {InTenant} AND PFAID <> 'DEFAULT' AND ISNULL(PFADescription, '') <> ''
            ORDER BY PFADescription
            """, For(tenant))).ToList();
    }

    public async Task SaveIdsAsync(Tenant tenant, string employeeId, StatutoryIds ids, string user)
    {
        using var connection = _factory.Create();
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();
        var values = For(tenant, new { EmployeeId = employeeId, ids.Tin, ids.Pfa, ids.RsaPin, ids.NhfNumber, ids.TaxState, User = user });

        await UpdateEmployeeAsync(connection, transaction, """
            Tax_Number = @Tin, PFANo = @RsaPin, StatePAYE = @TaxState,
            PFAID = ISNULL((SELECT TOP 1 p.PFAID FROM dbo.PayrollHRPayrollPFA p
                            WHERE p.CompanyID = @CompanyId AND p.DivisionID = @DivisionId
                              AND p.DepartmentID = @DepartmentId AND p.PFADescription = @Pfa),
                           ISNULL(@Pfa, 'DEFAULT'))
            """, values);

        await connection.ExecuteAsync($"""
            UPDATE dbo.PayrollPaymentDetails SET NhfNumber = @NhfNumber, UpdatedBy = @User, UpdatedAt = GETDATE()
            WHERE {InTenant} AND EmployeeID = @EmployeeId;
            IF @@ROWCOUNT = 0
                INSERT INTO dbo.PayrollPaymentDetails
                    (CompanyID, DivisionID, DepartmentID, EmployeeID, NhfNumber, UpdatedBy, UpdatedAt)
                VALUES (@CompanyId, @DivisionId, @DepartmentId, @EmployeeId, @NhfNumber, @User, GETDATE());
            """, values, transaction);

        transaction.Commit();
    }

    public async Task<int?> SubmitAsync(
        Tenant tenant, string employeeId, string user, string currentJson, string proposedJson)
    {
        using var connection = _factory.Create();

        return await connection.ExecuteScalarAsync<int?>($"""
            INSERT INTO dbo.PayrollPaymentChanges
                (CompanyID, DivisionID, DepartmentID, EmployeeID, ChangedAt, ChangedBy, CurrentJson, ProposedJson, Status)
            SELECT @CompanyId, @DivisionId, @DepartmentId, @EmployeeId, GETDATE(), @User, @Current, @Proposed, 'Pending'
            WHERE NOT EXISTS (SELECT 1 FROM dbo.PayrollPaymentChanges WITH (UPDLOCK, HOLDLOCK)
                              WHERE {InTenant} AND EmployeeID = @EmployeeId AND Status = 'Pending');
            SELECT CAST(CASE WHEN @@ROWCOUNT = 0 THEN NULL ELSE SCOPE_IDENTITY() END AS int);
            """, For(tenant, new { EmployeeId = employeeId, User = user, Current = currentJson, Proposed = proposedJson }));
    }

    public async Task<IReadOnlyList<PaymentChangeRow>> GetPendingAsync(Tenant tenant, string? employeeId = null, int? id = null)
    {
        using var connection = _factory.Create();

        return (await connection.QueryAsync<PaymentChangeRow>("""
            SELECT c.Id, c.EmployeeID AS EmployeeId, ISNULL(NULLIF(e.EmployeeName, ''), c.EmployeeID) AS EmployeeName,
                   c.ChangedAt, c.ChangedBy, c.CurrentJson, c.ProposedJson
            FROM dbo.PayrollPaymentChanges c
            LEFT JOIN dbo.PayrollEmployees e
                ON e.CompanyID = c.CompanyID AND e.DivisionID = c.DivisionID
               AND e.DepartmentID = c.DepartmentID AND e.EmployeeID = c.EmployeeID
            WHERE c.CompanyID = @CompanyId AND c.DivisionID = @DivisionId AND c.DepartmentID = @DepartmentId
              AND c.Status = 'Pending'
              AND (@EmployeeId IS NULL OR c.EmployeeID = @EmployeeId) AND (@Id IS NULL OR c.Id = @Id)
            ORDER BY c.Id
            """, For(tenant, new { EmployeeId = employeeId, Id = id }))).ToList();
    }

    public async Task<bool> CloseAsync(Tenant tenant, int id, string status, string decidedBy, string? comment)
    {
        using var connection = _factory.Create();
        return await DecideAsync(connection, null, tenant, id, status, decidedBy, comment);
    }

    public async Task<bool> ApproveAsync(
        Tenant tenant, int id, string employeeId, GuardedDetails details, string changedBy, string decidedBy, string? comment)
    {
        using var connection = _factory.Create();
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();

        // Claimed first, so a change can only ever be applied once.
        if (!await DecideAsync(connection, transaction, tenant, id, "Approved", decidedBy, comment))
            return false;

        var values = For(tenant, new
        {
            EmployeeId = employeeId, details.BankName, details.AccountNumber, details.AccountName,
            details.AnnualRent, User = changedBy
        });

        // A sort code belongs to the old bank, so it is cleared when the bank changes.
        await UpdateEmployeeAsync(connection, transaction, """
            BnkSortCode = CASE WHEN ISNULL(BankID, '') = ISNULL(@BankName, 'DEFAULT') THEN BnkSortCode END,
            BankID = ISNULL(@BankName, 'DEFAULT'), AccountNo = @AccountNumber
            """, values);

        await connection.ExecuteAsync($"""
            UPDATE dbo.PayrollPaymentDetails SET AccountName = @AccountName, UpdatedBy = @User, UpdatedAt = GETDATE()
            WHERE {InTenant} AND EmployeeID = @EmployeeId;
            IF @@ROWCOUNT = 0
                INSERT INTO dbo.PayrollPaymentDetails
                    (CompanyID, DivisionID, DepartmentID, EmployeeID, AccountName, UpdatedBy, UpdatedAt)
                VALUES (@CompanyId, @DivisionId, @DepartmentId, @EmployeeId, @AccountName, @User, GETDATE());

            UPDATE dbo.PayrollTaxProfiles SET AnnualRent = @AnnualRent, UpdatedBy = @User, UpdatedAt = GETDATE()
            WHERE {InTenant} AND EmployeeID = @EmployeeId;
            IF @@ROWCOUNT = 0 AND @AnnualRent > 0
                INSERT INTO dbo.PayrollTaxProfiles
                    (CompanyID, DivisionID, DepartmentID, EmployeeID, AnnualRent, PensionEnabled, NhfEnabled,
                     VoluntaryPension, Nhis, LifeAssurance, MortgageInterest, UpdatedBy, UpdatedAt)
                VALUES (@CompanyId, @DivisionId, @DepartmentId, @EmployeeId, @AnnualRent, 1, 0, 0, 0, 0, 0, @User, GETDATE());
            """, values, transaction);

        transaction.Commit();
        return true;
    }

    private static async Task<bool> DecideAsync(
        SqlConnection connection, SqlTransaction? transaction, Tenant tenant, int id, string status,
        string decidedBy, string? comment) =>
        await connection.ExecuteScalarAsync<int>($"""
            UPDATE dbo.PayrollPaymentChanges
            SET Status = @Status, DecidedBy = @DecidedBy, DecidedAt = GETDATE(), DecisionComment = @Comment
            WHERE {InTenant} AND Id = @Id AND Status = 'Pending';
            SELECT @@ROWCOUNT;
            """, For(tenant, new { Id = id, Status = status, DecidedBy = decidedBy, Comment = comment }), transaction) > 0;

    private static Task UpdateEmployeeAsync(
        SqlConnection connection, SqlTransaction transaction, string assignments, DynamicParameters values)
    {
        const string login = "CompanyID = @CompanyId AND DivisionID = @DivisionId AND DepartmentID = @DepartmentId AND Username = @EmployeeId";
        var columns = string.Join(", ", LoginColumns.Select(c => $"[{c}]"));
        var restore = string.Join(", ", LoginColumns.Select(c => $"u.[{c}] = b.[{c}]"));

        return connection.ExecuteAsync($"""
            SELECT {columns} INTO #login FROM dbo.Users WITH (UPDLOCK) WHERE {login};

            UPDATE dbo.PayrollEmployees SET {assignments}
            WHERE {InTenant} AND EmployeeID = @EmployeeId;

            UPDATE u SET {restore}
            FROM dbo.Users u CROSS JOIN #login b
            WHERE u.CompanyID = @CompanyId AND u.DivisionID = @DivisionId AND u.DepartmentID = @DepartmentId
              AND u.Username = @EmployeeId;

            DROP TABLE #login;
            """, values, transaction);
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
