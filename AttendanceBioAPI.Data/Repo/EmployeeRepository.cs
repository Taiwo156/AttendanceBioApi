using System.Security.Cryptography;
using AttendanceBioApi.Data.Database;
using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Helpers;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Data.Models.Requests;
using Dapper;

namespace AttendanceBioAPI.Data.Repo;

public class EmployeeRepository : IEmployeeRepository
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;
    private readonly EmployeeIdGenerator _employeeIdGenerator;
    private readonly QueryFilterBuilder _queryFilterBuilder;

    public EmployeeRepository(
        ISqlConnectionFactory sqlConnectionFactory,
        EmployeeIdGenerator employeeIdGenerator,
        QueryFilterBuilder queryFilterBuilder)
    {
        _sqlConnectionFactory = sqlConnectionFactory;
        _employeeIdGenerator = employeeIdGenerator;
        _queryFilterBuilder = queryFilterBuilder;
    }

    public async Task<QueryFilterResult<Employee>> GetAllAsync(
        string companyId,
        string divisionId,
        string departmentId,
        ListFilterRequest request,
        CancellationToken cancellationToken = default)
    {
        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync(cancellationToken);

        var parameters = new DynamicParameters();
        parameters.Add("CompanyId", companyId);
        parameters.Add("DivisionId", divisionId);
        parameters.Add("DepartmentId", departmentId);

        var configuration = _queryFilterBuilder.Configure(config => config
            .Alias("e")

            .Search(
                "EmployeeId",
                "EmployeeName",
                "EmployeeFirstname",
                "EmployeeOthername",
                "EmployeeEmailAddress",
                "EmployeePhone"
            )

            .Filter(
                "DepartmentId",
                "BranchCode",
                "EmployeeTypeId",
                "DesignationId",
                "ActiveYN"
            )

            .Sort(
                "EmployeeName",
                "HireDate",
                "EmployeeId"
            )

            .Map("EmployeeId", "EmployeeID")
            .Map("EmployeeTypeId", "EmployeeTypeID")
            .Map("EmployeeDepartmentId", "EmployeeDepartmentID")
            .Map("DesignationId", "DesignationID")
            .Map("EmployeeBiometricId", "EmployeeBiometricID")
            .Map("LineManagerEmployeeId", "LineManagerEmployeeID")
        );

        var whereClause = _queryFilterBuilder.BuildWhereClause(request, configuration, parameters);

        var orderBy = _queryFilterBuilder.BuildOrderBy(request, configuration);
        if (string.IsNullOrWhiteSpace(orderBy))
            orderBy = " ORDER BY e.EmployeeName ASC";

        var pagination = _queryFilterBuilder.BuildPagination(request, parameters);

        var sql = $"""
        SELECT
            e.CompanyID AS CompanyId,
            e.DivisionID AS DivisionId,
            e.DepartmentID AS DepartmentId,
            e.EmployeeID AS EmployeeId,
            e.EmployeeTypeID AS EmployeeTypeId,
            e.EmployeeUserName,
            e.EmployeeName,
            e.EmployeeFirstname,
            e.EmployeeOthername,
            e.EmployeeEmailAddress,
            e.EmployeePhone,
            e.EmployeeDepartmentID AS EmployeeDepartmentId,
            e.Department,
            e.HireDate,
            e.Birthday,
            e.GenderID AS GenderId,
            e.DesignationID AS DesignationId,
            e.BranchCode,
            e.EmployeeBiometricID AS EmployeeBiometricId,
            e.ActiveYN,
            e.LineManagerEmployeeID AS LineManagerEmployeeId,
            CASE
                WHEN m.EmployeeID IS NULL THEN NULL
                ELSE COALESCE(
                    NULLIF(LTRIM(RTRIM(m.EmployeeName)), ''),
                    NULLIF(LTRIM(RTRIM(ISNULL(m.EmployeeFirstname, '') + ' ' + ISNULL(m.EmployeeOthername, ''))), ''),
                    m.EmployeeID
                )
            END AS LineManagerName
        FROM dbo.PayrollEmployees e
        LEFT JOIN dbo.PayrollEmployees m
            ON m.CompanyID = e.CompanyID
           AND m.DivisionID = e.DivisionID
           AND m.DepartmentID = e.DepartmentID
           AND m.EmployeeID = e.LineManagerEmployeeID
        WHERE e.CompanyID = @CompanyId
          AND e.DivisionID = @DivisionId
          AND e.DepartmentID = @DepartmentId
        {whereClause}
        {orderBy}
        {pagination};
        """;

        var employees = await connection.QueryAsync<Employee>(
            new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));

        var countSql = $"""
        SELECT COUNT(*)
        FROM dbo.PayrollEmployees e
        WHERE e.CompanyID = @CompanyId
          AND e.DivisionID = @DivisionId
          AND e.DepartmentID = @DepartmentId
        {whereClause};
        """;

        var total = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(countSql, parameters, cancellationToken: cancellationToken));

        return new QueryFilterResult<Employee>
        {
            Items = employees.ToList(),
            Total = total,
            Page = request.Page,
            Limit = request.Limit
        };
    }

    public async Task<Employee?> GetByIdAsync(
        string companyId,
        string divisionId,
        string departmentId,
        string employeeId)
    {
        const string sql = @"
            SELECT
                e.CompanyID AS CompanyId,
                e.DivisionID AS DivisionId,
                e.DepartmentID AS DepartmentId,
                e.EmployeeID AS EmployeeId,
                e.EmployeeTypeID AS EmployeeTypeId,
                e.EmployeeUserName,
                e.EmployeeName,
                e.EmployeeFirstname,
                e.EmployeeOthername,
                e.EmployeeEmailAddress,
                e.EmployeePhone,
                e.EmployeeDepartmentID AS EmployeeDepartmentId,
                e.Department,
                e.HireDate,
                e.Birthday,
                e.GenderID AS GenderId,
                e.DesignationID AS DesignationId,
                e.BranchCode,
                e.EmployeeBiometricID AS EmployeeBiometricId,
                e.ActiveYN,
                e.LineManagerEmployeeID AS LineManagerEmployeeId,
                CASE
                    WHEN m.EmployeeID IS NULL THEN NULL
                    ELSE COALESCE(
                        NULLIF(LTRIM(RTRIM(m.EmployeeName)), ''),
                        NULLIF(LTRIM(RTRIM(ISNULL(m.EmployeeFirstname, '') + ' ' + ISNULL(m.EmployeeOthername, ''))), ''),
                        m.EmployeeID
                    )
                END AS LineManagerName
            FROM dbo.PayrollEmployees e
            LEFT JOIN dbo.PayrollEmployees m
                ON m.CompanyID = e.CompanyID
               AND m.DivisionID = e.DivisionID
               AND m.DepartmentID = e.DepartmentID
               AND m.EmployeeID = e.LineManagerEmployeeID
            WHERE e.CompanyID = @CompanyId
              AND e.DivisionID = @DivisionId
              AND e.DepartmentID = @DepartmentId
              AND e.EmployeeID = @EmployeeId";

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();

        return await connection.QuerySingleOrDefaultAsync<Employee>(
            sql,
            new { CompanyId = companyId, DivisionId = divisionId, DepartmentId = departmentId, EmployeeId = employeeId });
    }

    public async Task<bool> ExistsAsync(
        string companyId,
        string divisionId,
        string departmentId,
        string employeeId)
    {
        const string sql = @"
            SELECT COUNT(1)
            FROM dbo.PayrollEmployees
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND EmployeeID = @EmployeeId";

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();

        var count = await connection.ExecuteScalarAsync<int>(
            sql,
            new { CompanyId = companyId, DivisionId = divisionId, DepartmentId = departmentId, EmployeeId = employeeId });

        return count > 0;
    }

    private const string PasswordCharacters =
        "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";

    public async Task<bool> CreateAsync(Employee employee)
    {
        if (!string.IsNullOrWhiteSpace(employee.EmployeeBiometricId))
            employee.EmployeeId = employee.EmployeeBiometricId.Trim();

        if (string.IsNullOrWhiteSpace(employee.LineManagerEmployeeId))
            employee.LineManagerEmployeeId = null;

        const string checkExistsSql = @"
        DECLARE @Count int;

        SELECT @Count = COUNT(1)
        FROM dbo.PayrollEmployees
        WHERE CompanyID = @CompanyId
          AND DivisionID = @DivisionId
          AND DepartmentID = @DepartmentId
          AND EmployeeID = @EmployeeId;

        SELECT @Count = @Count + COUNT(1)
        FROM dbo.Users
        WHERE CompanyID = @CompanyId
          AND DivisionID = @DivisionId
          AND DepartmentID = @DepartmentId
          AND Username = @EmployeeId;

        SELECT @Count;";

        const string insertSql = @"
        INSERT INTO dbo.PayrollEmployees
        (
            CompanyID, DivisionID, DepartmentID, EmployeeID,
            EmployeeTypeID, EmployeeUserName, EmployeeName, EmployeeFirstname, EmployeeOthername,
            EmployeeEmailAddress, EmployeePhone, EmployeeDepartmentID, Department,
            HireDate, Birthday, GenderID, DesignationID, BranchCode,
            EmployeeBiometricID, ActiveYN,
            LineManagerEmployeeID, EmployeePassword
        )
        VALUES
        (
            @CompanyId, @DivisionId, @DepartmentId, @EmployeeId,
            @EmployeeTypeId, @EmployeeUserName, @EmployeeName, @EmployeeFirstname, @EmployeeOthername,
            @EmployeeEmailAddress, @EmployeePhone, @EmployeeDepartmentId, @Department,
            @HireDate, @Birthday, @GenderId, @DesignationId, @BranchCode,
            @EmployeeBiometricId, @ActiveYN,
            @LineManagerEmployeeId, @UnusablePassword
        );";

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();

        using var transaction = connection.BeginTransaction();
        try
        {
            await _employeeIdGenerator.AcquireLockAsync(
                connection, transaction,
                employee.CompanyId, employee.DivisionId, employee.DepartmentId);

            if (string.IsNullOrWhiteSpace(employee.EmployeeId))
            {
                employee.EmployeeId = await _employeeIdGenerator.GenerateNextIdAsync(
                    connection, transaction,
                    employee.CompanyId, employee.DivisionId, employee.DepartmentId);
            }
            else
            {
                employee.EmployeeId = employee.EmployeeId.Trim();
            }

            // Default device PIN to the EmployeeID so ADMS punches match.
            if (string.IsNullOrWhiteSpace(employee.EmployeeBiometricId))
                employee.EmployeeBiometricId = employee.EmployeeId;

            // Inserting an employee under an existing login would overwrite that login.
            var exists = await connection.ExecuteScalarAsync<int>(
                checkExistsSql,
                new
                {
                    employee.CompanyId,
                    employee.DivisionId,
                    employee.DepartmentId,
                    employee.EmployeeId
                },
                transaction);

            if (exists > 0)
            {
                await transaction.RollbackAsync();
                return false;
            }

            // Without a value the column defaults to a known password, and type 'User' rows get a login.
            var parameters = new DynamicParameters(employee);
            parameters.Add("UnusablePassword", RandomNumberGenerator.GetString(PasswordCharacters, 15));

            await connection.ExecuteAsync(insertSql, parameters, transaction);
            await transaction.CommitAsync();
            return true;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task UpdateAsync(Employee employee)
    {
        // Default device PIN to the EmployeeID so ADMS punches match.
        if (string.IsNullOrWhiteSpace(employee.EmployeeBiometricId))
            employee.EmployeeBiometricId = employee.EmployeeId;

        if (string.IsNullOrWhiteSpace(employee.LineManagerEmployeeId))
            employee.LineManagerEmployeeId = null;

        const string sql = @"
            UPDATE dbo.PayrollEmployees
            SET
                EmployeeTypeID = @EmployeeTypeId,
                EmployeeUserName = @EmployeeUserName,
                EmployeeName = @EmployeeName,
                EmployeeFirstname = @EmployeeFirstname,
                EmployeeOthername = @EmployeeOthername,
                EmployeeEmailAddress = @EmployeeEmailAddress,
                EmployeePhone = @EmployeePhone,
                EmployeeDepartmentID = @EmployeeDepartmentId,
                Department = @Department,
                HireDate = @HireDate,
                Birthday = @Birthday,
                GenderID = @GenderId,
                DesignationID = @DesignationId,
                BranchCode = @BranchCode,
                EmployeeBiometricID = @EmployeeBiometricId,
                ActiveYN = @ActiveYN,
                LineManagerEmployeeID = @LineManagerEmployeeId,
                LastEditDate = GETUTCDATE()
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND EmployeeID = @EmployeeId";

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();
        await connection.ExecuteAsync(sql, employee);
    }

    public async Task DeleteAsync(
        string companyId,
        string divisionId,
        string departmentId,
        string employeeId)
    {
        const string sql = @"
            DELETE FROM dbo.PayrollEmployees
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND EmployeeID = @EmployeeId";

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();

        await connection.ExecuteAsync(sql, new { CompanyId = companyId, DivisionId = divisionId, DepartmentId = departmentId, EmployeeId = employeeId });
    }

    public async Task<string> GenerateEmployeeIdAsync(
        string companyId,
        string divisionId,
        string departmentId)
    {
        const string sql = @"
        SELECT EmployeeID
        FROM dbo.PayrollEmployees
        WHERE CompanyID = @CompanyId
          AND DivisionID = @DivisionId
          AND DepartmentID = @DepartmentId
          AND EmployeeID LIKE 'EMP%';";

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();

        var existingIds = await connection.QueryAsync<string>(sql, new { CompanyId = companyId, DivisionId = divisionId, DepartmentId = departmentId });

        var maxNumber = 0;
        foreach (var id in existingIds)
        {
            if (string.IsNullOrWhiteSpace(id)) continue;
            if (!id.StartsWith("EMP", StringComparison.OrdinalIgnoreCase)) continue;
            if (int.TryParse(id[3..], out var number))
                maxNumber = Math.Max(maxNumber, number);
        }

        return $"EMP{maxNumber + 1:D3}";
    }

    public async Task<bool> ExistsByBiometricIdAsync(
        string companyId,
        string divisionId,
        string departmentId,
        string biometricId)
    {
        if (string.IsNullOrWhiteSpace(biometricId)) return false;

        using var connection = _sqlConnectionFactory.Create();

        const string sql = @"
        SELECT CASE WHEN EXISTS
        (
            SELECT 1
            FROM dbo.PayrollEmployees
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND LTRIM(RTRIM(EmployeeBiometricID)) = @BiometricId
        )
        THEN CAST(1 AS BIT)
        ELSE CAST(0 AS BIT)
        END;";

        return await connection.QuerySingleAsync<bool>(sql, new
        {
            CompanyId = companyId,
            DivisionId = divisionId,
            DepartmentId = departmentId,
            BiometricId = biometricId.Trim()
        });
    }

    public async Task<Employee?> GetByBiometricIdAsync(
        string companyId,
        string divisionId,
        string departmentId,
        string biometricId)
    {
        using var connection = _sqlConnectionFactory.Create();

        const string sql = @"
        SELECT TOP (1) *
        FROM dbo.PayrollEmployees
        WHERE CompanyID = @CompanyId
          AND DivisionID = @DivisionId
          AND DEPARTMENTID = @DepartmentId
          AND LTRIM(RTRIM(EmployeeBiometricID)) = @BiometricId;";

        return await connection.QueryFirstOrDefaultAsync<Employee>(
            sql,
            new { CompanyId = companyId, DivisionId = divisionId, DepartmentId = departmentId, BiometricId = biometricId.Trim() });
    }

    // NEW: line manager candidates
    public async Task<IReadOnlyList<LineManagerCandidate>> GetLineManagerCandidatesAsync(
        string companyId,
        string divisionId,
        string departmentId,
        string? excludeEmployeeId,
        CancellationToken cancellationToken = default)
    {
        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync(cancellationToken);

        var sql = @"
            SELECT
                EmployeeID AS EmployeeId,
                EmployeeName,
                EmployeeFirstname,
                EmployeeOthername
            FROM dbo.PayrollEmployees
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND ActiveYN = 1
              AND LTRIM(RTRIM(ISNULL(EmployeeID, ''))) <> ''";

        if (!string.IsNullOrWhiteSpace(excludeEmployeeId))
            sql += " AND EmployeeID <> @ExcludeEmployeeId";

        sql += " ORDER BY ISNULL(EmployeeName, EmployeeFirstname)";

        var rows = await connection.QueryAsync<LineManagerCandidate>(
            new CommandDefinition(sql,
                new
                {
                    CompanyId = companyId,
                    DivisionId = divisionId,
                    DepartmentId = departmentId,
                    ExcludeEmployeeId = excludeEmployeeId
                },
                cancellationToken: cancellationToken));

        return rows.ToList();
    }
}