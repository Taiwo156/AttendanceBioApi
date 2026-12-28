using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioApi.Models.Auth;
using Dapper;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioApi.Data.Database;

namespace AttendanceBioAPI.Data.Auth;

public class UserRepository : IUserRepository
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;

    public UserRepository(ISqlConnectionFactory sqlConnectionFactory)
    {
        _sqlConnectionFactory = sqlConnectionFactory;
    }

    public async Task<Users?> GetByCredentialsAsync(
    string companyId,
    string username)
    {
        const string sql = """
        SELECT
            CompanyID AS CompanyId,
            DivisionID AS DivisionId,
            DepartmentID AS DepartmentId,
            Username,
            Password,
            FirstName,
            MiddleName,
            LastName,
            Email,
            Phone,
            BranchCode,
            UserGroupID AS UserGroupId,
            RoleId,
            Active,
            PasswordExpires,
            PasswordExpiresDate,
            RefreshToken,
            RefreshTokenExpiry,
            Id
        FROM dbo.Users
        WHERE CompanyID = @CompanyId
          AND Username = @Username;
        """;

        using var connection = _sqlConnectionFactory.Create();

        await connection.OpenAsync();

        return await connection.QuerySingleOrDefaultAsync<Users>(
            sql,
            new
            {
                CompanyId = companyId,
                Username = username
            });
    }

    public async Task<Users?> GetByRefreshTokenAsync(string refreshToken)
    {
        const string sql = """
            SELECT
                CompanyID AS CompanyId,
                DivisionID AS DivisionId,
                DepartmentID AS DepartmentId,
                Username,
                Password,
                FirstName,
                MiddleName,
                LastName,
                Email,
                Phone,
                BranchCode,
                UserGroupID AS UserGroupId,
                RoleId,
                Active,
                PasswordExpires,
                PasswordExpiresDate,
                RefreshToken,
                RefreshTokenExpiry,
                Id
            FROM dbo.Users
            WHERE RefreshToken = @RefreshToken;
            """;

        using var connection = _sqlConnectionFactory.Create();

        await connection.OpenAsync();

        return await connection.QuerySingleOrDefaultAsync<Users>(
            sql,
            new
            {
                RefreshToken = refreshToken
            });
    }

    public async Task RecordLoginAsync(string companyId, string divisionId, string departmentId, string username)
    {
        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();

        await connection.ExecuteAsync("""
            INSERT INTO dbo.AuditLogin
                (CompanyID, DivisionID, DepartmentID, EmployeeID, LoginDateTime, LoginType, MachineName)
            VALUES (@CompanyId, @DivisionId, @DepartmentId, @Username, GETDATE(), 1, 'AttendanceBio');
            """,
            new { CompanyId = companyId, DivisionId = divisionId, DepartmentId = departmentId, Username = username });
    }

    public async Task UpdateRefreshTokenAsync(
        string companyId,
        string divisionId,
        string departmentId,
        string username,
        string refreshToken,
        DateTime refreshTokenExpiry)
    {
        const string sql = """
            UPDATE dbo.Users
            SET
                RefreshToken = @RefreshToken,
                RefreshTokenExpiry = @RefreshTokenExpiry
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND Username = @Username;
            """;

        using var connection = _sqlConnectionFactory.Create();

        await connection.OpenAsync();

        await connection.ExecuteAsync(
            sql,
            new
            {
                CompanyId = companyId,
                DivisionId = divisionId,
                DepartmentId = departmentId,
                Username = username,
                RefreshToken = refreshToken,
                RefreshTokenExpiry = refreshTokenExpiry
            });
    }

    public async Task ClearRefreshTokenAsync(
        string companyId,
        string divisionId,
        string departmentId,
        string username)
    {
        const string sql = """
            UPDATE dbo.Users
            SET
                RefreshToken = NULL,
                RefreshTokenExpiry = NULL
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND Username = @Username;
            """;

        using var connection = _sqlConnectionFactory.Create();

        await connection.OpenAsync();

        await connection.ExecuteAsync(
            sql,
            new
            {
                CompanyId = companyId,
                DivisionId = divisionId,
                DepartmentId = departmentId,
                Username = username
            });
    }

    private const string ScopedUser = """
        CompanyID = @CompanyId AND DivisionID = @DivisionId
        AND DepartmentID = @DepartmentId AND Username = @Username
        """;

    public async Task<IReadOnlyList<UserAccount>> ListAccountsAsync(
        string companyId, string divisionId, string departmentId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT u.Username, u.FirstName, u.LastName, u.Email, u.Phone, ISNULL(u.Active, 0) AS Active,
                   (SELECT MAX(l.LoginDateTime) FROM dbo.AuditLogin l
                    WHERE l.CompanyID = u.CompanyID AND l.DivisionID = u.DivisionID
                      AND l.DepartmentID = u.DepartmentID AND l.EmployeeID = u.Username) AS LastSignIn
            FROM dbo.Users u
            WHERE u.CompanyID = @CompanyId AND u.DivisionID = @DivisionId AND u.DepartmentID = @DepartmentId
            ORDER BY u.Username;

            SELECT u.Username, r.RoleName
            FROM dbo.Users u
            INNER JOIN dbo.Roles r ON r.CompanyID = u.CompanyID AND r.DivisionID = u.DivisionID
                AND r.DepartmentID = u.DepartmentID AND r.RoleId = u.RoleId
            WHERE u.CompanyID = @CompanyId AND u.DivisionID = @DivisionId AND u.DepartmentID = @DepartmentId;
            """;

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync(ct);

        using var results = await connection.QueryMultipleAsync(new CommandDefinition(sql,
            new { CompanyId = companyId, DivisionId = divisionId, DepartmentId = departmentId },
            cancellationToken: ct));

        var users = (await results.ReadAsync<UserAccount>()).ToList();
        var roles = (await results.ReadAsync<(string Username, string RoleName)>())
            .ToLookup(r => r.Username, r => r.RoleName, StringComparer.OrdinalIgnoreCase);

        foreach (var user in users)
            user.Roles = roles[user.Username].ToList();

        return users;
    }

    // Login looks users up by company and username, so it must be unique company-wide.
    public async Task<bool> UsernameExistsAsync(string companyId, string username, CancellationToken ct = default)
    {
        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync(ct);

        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.Users WHERE CompanyID = @CompanyId AND Username = @Username",
            new { CompanyId = companyId, Username = username }, cancellationToken: ct)) > 0;
    }

    public async Task<bool> LoginExistsAsync(
        string companyId, string divisionId, string departmentId, string username, CancellationToken ct = default)
    {
        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync(ct);

        return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(1) FROM dbo.Users WHERE {ScopedUser}",
            new { CompanyId = companyId, DivisionId = divisionId, DepartmentId = departmentId, Username = username },
            cancellationToken: ct)) > 0;
    }

    // Users are PayrollEmployees rows; a trigger creates the dbo.Users row for a new one of type 'User'.
    public async Task CreateAccountAsync(
        string companyId, string divisionId, string departmentId,
        CreateUserRequest request, string passwordHash, CancellationToken ct = default)
    {
        // An existing employee keeps their record and gets a login linked to it.
        var linkEmployee = $"""
            INSERT INTO dbo.Users
                (CompanyID, DivisionID, DepartmentID, Username, Password,
                 FirstName, LastName, Email, Phone, Active, PasswordExpires)
            VALUES
                (@CompanyId, @DivisionId, @DepartmentId, @Username, @Password,
                 @FirstName, @LastName, @Email, @Phone, @Active, 0);

            {LoginEmployeeSync.Sql("""
                ,
                EmployeeFirstname = ISNULL(NULLIF(u.FirstName, ''), p.EmployeeFirstname),
                EmployeeOthername = ISNULL(NULLIF(p.EmployeeOthername, ''), u.LastName),
                EmployeeEmailAddress = ISNULL(NULLIF(u.Email, ''), p.EmployeeEmailAddress),
                EmployeePhone = ISNULL(NULLIF(u.Phone, ''), p.EmployeePhone)
                """)}
            """;

        const string newEmployee = """
            INSERT INTO dbo.PayrollEmployees
                (CompanyID, DivisionID, DepartmentID, EmployeeID, EmployeeTypeID,
                 EmployeePassword, EmployeePasswordExpires, EmployeeName, EmployeeFirstname,
                 EmployeeOthername, EmployeeEmailAddress, EmployeePhone, ActiveYN)
            VALUES
                (@CompanyId, @DivisionId, @DepartmentId, @Username, 'User',
                 @Password, 0, NULLIF(LTRIM(RTRIM(ISNULL(@FirstName, '') + ' ' + ISNULL(@LastName, ''))), ''),
                 @FirstName, @LastName, @Email, @Phone, @Active);
            """;

        var parameters = new
        {
            CompanyId = companyId,
            DivisionId = divisionId,
            DepartmentId = departmentId,
            request.Username,
            Password = passwordHash,
            request.FirstName,
            request.LastName,
            request.Email,
            request.Phone,
            request.Active
        };

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync(ct);
        using var transaction = connection.BeginTransaction();

        var isEmployee = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(1) FROM dbo.PayrollEmployees WITH (UPDLOCK, HOLDLOCK)
            WHERE CompanyID = @CompanyId AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId AND EmployeeID = @Username
            """, parameters, transaction, cancellationToken: ct)) > 0;

        await connection.ExecuteAsync(new CommandDefinition(
            isEmployee ? linkEmployee : newEmployee, parameters, transaction, cancellationToken: ct));

        if (!isEmployee)
        {
            // The trigger does not carry the last name across.
            var created = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"""
                UPDATE dbo.Users SET LastName = @LastName WHERE {ScopedUser};
                SELECT @@ROWCOUNT;
                """, parameters, transaction, cancellationToken: ct));

            if (created == 0)
                throw new InvalidOperationException("The database did not create a login for the new user.");
        }

        await transaction.CommitAsync(ct);
    }

    public async Task<bool> UpdateAccountAsync(
        string companyId, string divisionId, string departmentId, string username,
        SaveUserRequest request, CancellationToken ct = default)
    {
        // Deactivating also ends the user's ability to refresh a session.
        // A middle name or a separate full name kept on the employee record is left alone.
        var sql = $"""
            DECLARE @OldFirst nvarchar(50), @OldLast nvarchar(50), @Rows int;
            SELECT @OldFirst = FirstName, @OldLast = LastName FROM dbo.Users WHERE {ScopedUser};

            UPDATE dbo.Users
            SET FirstName = @FirstName, LastName = @LastName, Email = @Email, Phone = @Phone,
                Active = @Active,
                RefreshToken = CASE WHEN @Active = 1 THEN RefreshToken ELSE NULL END
            WHERE {ScopedUser};
            SET @Rows = @@ROWCOUNT;

            {LoginEmployeeSync.Sql("""
                ,
                EmployeeFirstname = u.FirstName,
                EmployeeOthername = CASE WHEN ISNULL(p.EmployeeOthername, '') IN ('', ISNULL(@OldLast, ''))
                    THEN u.LastName ELSE p.EmployeeOthername END,
                EmployeeName = CASE WHEN ISNULL(p.EmployeeName, '') IN
                        ('', LTRIM(RTRIM(ISNULL(@OldFirst, '') + ' ' + ISNULL(@OldLast, ''))))
                    THEN NULLIF(LTRIM(RTRIM(ISNULL(u.FirstName, '') + ' ' + ISNULL(u.LastName, ''))), '')
                    ELSE p.EmployeeName END,
                EmployeeEmailAddress = u.Email,
                EmployeePhone = u.Phone
                """)}

            SELECT @Rows;
            """;

        return await ExecuteInTransactionAsync(sql, new
        {
            CompanyId = companyId,
            DivisionId = divisionId,
            DepartmentId = departmentId,
            Username = username,
            request.FirstName,
            request.LastName,
            request.Email,
            request.Phone,
            request.Active
        }, ct) > 0;
    }

    public async Task<bool> SetPasswordAsync(
        string companyId, string divisionId, string departmentId, string username,
        string passwordHash, CancellationToken ct = default)
    {
        var sql = $"""
            DECLARE @Rows int;

            UPDATE dbo.Users
            SET Password = @Password, PasswordChangedDate = GETDATE(),
                RefreshToken = NULL, RefreshTokenExpiry = NULL
            WHERE {ScopedUser};
            SET @Rows = @@ROWCOUNT;

            {LoginEmployeeSync.Sql()}

            SELECT @Rows;
            """;

        return await ExecuteInTransactionAsync(sql, new
        {
            CompanyId = companyId,
            DivisionId = divisionId,
            DepartmentId = departmentId,
            Username = username,
            Password = passwordHash
        }, ct) > 0;
    }

    private async Task<int> ExecuteInTransactionAsync(string sql, object parameters, CancellationToken ct)
    {
        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync(ct);
        using var transaction = connection.BeginTransaction();

        var rows = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(sql, parameters, transaction, cancellationToken: ct));

        await transaction.CommitAsync(ct);
        return rows;
    }
}
