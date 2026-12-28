using AttendanceBioApi.Data.Database;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Data.Security;
using Dapper;

namespace AttendanceBioAPI.Data.Repo;

public class PermissionRepository : IPermissionRepository
{
    private readonly ISqlConnectionFactory _factory;

    public PermissionRepository(ISqlConnectionFactory factory)
    {
        _factory = factory;
    }

    private static bool IsValidColumnName(string columnName)
    {
        return ColumnNameValidator.IsSafeColumnName(columnName);
    }

    public async Task<IReadOnlyList<PermissionUserBasic>> ListUsersInCompanyAsync(
        string companyId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(companyId))
            throw new ArgumentException("Company ID cannot be null or empty.", nameof(companyId));

        using var connection = _factory.Create();
        await connection.OpenAsync(ct);

        const string sql = @"
            SELECT Username, FirstName, LastName
            FROM dbo.Users
            WHERE CompanyID = @CompanyId
            ORDER BY Username";

        var rows = await connection.QueryAsync<PermissionUserBasic>(
            new CommandDefinition(sql, new { CompanyId = companyId }, cancellationToken: ct));

        return rows.ToList();
    }

    public async Task<int> CountUsersWithAccessColumnAsync(
        string companyId, string columnName, string? excludeUsername = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(companyId))
            throw new ArgumentException("Company ID cannot be null or empty.", nameof(companyId));

        if (string.IsNullOrWhiteSpace(columnName))
            throw new ArgumentException("Column name cannot be null or empty.", nameof(columnName));

        if (!IsValidColumnName(columnName))
            throw new ArgumentException($"Invalid column name format: {columnName}", nameof(columnName));

        using var connection = _factory.Create();
        await connection.OpenAsync(ct);

        var sql = $@"
            SELECT COUNT(1)
            FROM dbo.AccessPermissions
            WHERE CompanyID = @CompanyId
              AND [{columnName}] = 1
              AND (@ExcludeUsername IS NULL OR EmployeeID <> @ExcludeUsername)";

        return await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(sql, new { CompanyId = companyId, ExcludeUsername = excludeUsername }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<PermissionUserBasic>> ListUsersInScopeAsync(
        string companyId, string divisionId, string departmentId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(companyId))
            throw new ArgumentException("Company ID cannot be null or empty.", nameof(companyId));

        using var connection = _factory.Create();
        await connection.OpenAsync(ct);

        var hasDiv = !string.IsNullOrWhiteSpace(divisionId);
        var hasDep = !string.IsNullOrWhiteSpace(departmentId);

        var sql = @"
            SELECT Username, FirstName, LastName
            FROM dbo.Users
            WHERE CompanyID = @C" +
            (hasDiv ? " AND DivisionID = @D" : string.Empty) +
            (hasDep ? " AND DepartmentID = @Dep" : string.Empty) +
            " ORDER BY Username";

        var rows = await connection.QueryAsync<PermissionUserBasic>(
            new CommandDefinition(sql,
                new { C = companyId, D = divisionId, Dep = departmentId },
                cancellationToken: ct));

        return rows.ToList();
    }

    public async Task<bool> UserExistsAsync(
        string companyId, string divisionId, string departmentId,
        string username, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(companyId))
            throw new ArgumentException("Company ID cannot be null or empty.", nameof(companyId));

        if (string.IsNullOrWhiteSpace(username))
            throw new ArgumentException("Username cannot be null or empty.", nameof(username));

        using var connection = _factory.Create();
        await connection.OpenAsync(ct);

        var hasDiv = !string.IsNullOrWhiteSpace(divisionId);
        var hasDep = !string.IsNullOrWhiteSpace(departmentId);

        var sql = @"
            SELECT COUNT(1) FROM dbo.Users
            WHERE CompanyID = @C AND Username = @U" +
            (hasDiv ? " AND DivisionID = @D" : string.Empty) +
            (hasDep ? " AND DepartmentID = @Dep" : string.Empty);

        var count = await connection.ExecuteScalarAsync<int>(new CommandDefinition(sql,
            new { C = companyId, D = divisionId, Dep = departmentId, U = username },
            cancellationToken: ct));

        return count > 0;
    }

    public async Task<IReadOnlyDictionary<string, bool>?> GetAccessColumnsForUserAsync(
        string companyId, string divisionId, string departmentId,
        string employeeId, IEnumerable<string> columns,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(companyId))
            throw new ArgumentException("Company ID cannot be null or empty.", nameof(companyId));

        if (string.IsNullOrWhiteSpace(employeeId))
            throw new ArgumentException("Employee ID cannot be null or empty.", nameof(employeeId));

        var result = await GetAccessColumnsForUsersAsync(
            companyId, divisionId, departmentId,
            new[] { employeeId }, columns, ct);

        return result.TryGetValue(employeeId, out var cols) ? cols : null;
    }

    public async Task<IReadOnlyDictionary<string, IReadOnlyDictionary<string, bool>>> GetAccessColumnsForUsersAsync(
        string companyId, string divisionId, string departmentId,
        IEnumerable<string> usernames, IEnumerable<string> columns,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(companyId))
            throw new ArgumentException("Company ID cannot be null or empty.", nameof(companyId));

        var userList = usernames?
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? new List<string>();

        if (userList.Count == 0)
            return new Dictionary<string, IReadOnlyDictionary<string, bool>>(StringComparer.OrdinalIgnoreCase);

        var colList = columns?
            .Where(c => !string.IsNullOrWhiteSpace(c) && IsValidColumnName(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? new List<string>();

        if (colList.Count == 0)
            return new Dictionary<string, IReadOnlyDictionary<string, bool>>(StringComparer.OrdinalIgnoreCase);

        using var connection = _factory.Create();
        await connection.OpenAsync(ct);

        var hasDiv = !string.IsNullOrWhiteSpace(divisionId);
        var hasDep = !string.IsNullOrWhiteSpace(departmentId);

        var sql = $@"
            SELECT EmployeeID AS EmployeeId, {string.Join(", ", colList.Select(c => $"[{c}]"))}
            FROM dbo.AccessPermissions
            WHERE CompanyID = @C" +
            (hasDiv ? " AND DivisionID = @D" : string.Empty) +
            (hasDep ? " AND DepartmentID = @Dep" : string.Empty) +
            " AND EmployeeID IN @Usernames";

        var rows = await connection.QueryAsync(new CommandDefinition(sql,
            new { C = companyId, D = divisionId, Dep = departmentId, Usernames = userList },
            cancellationToken: ct));

        var result = new Dictionary<string, IReadOnlyDictionary<string, bool>>(StringComparer.OrdinalIgnoreCase);

        foreach (var r in rows)
        {
            var dict = (IDictionary<string, object>)r;
            var empId = dict["EmployeeId"]?.ToString() ?? "";
            if (empId.Length == 0) continue;

            var cols = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in colList)
                cols[c] = dict.TryGetValue(c, out var v) && v is bool b && b;
            result[empId] = cols;
        }

        return result;
    }

    public async Task EnsureAccessRowAsync(
        string companyId, string divisionId, string departmentId,
        string employeeId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(companyId))
            throw new ArgumentException("Company ID cannot be null or empty.", nameof(companyId));

        if (string.IsNullOrWhiteSpace(employeeId))
            throw new ArgumentException("Employee ID cannot be null or empty.", nameof(employeeId));

        using var connection = _factory.Create();
        await connection.OpenAsync(ct);

        var divValue = divisionId ?? string.Empty;
        var depValue = departmentId ?? string.Empty;

        const string sql = @"
            IF NOT EXISTS (
                SELECT 1 FROM dbo.AccessPermissions
                WHERE CompanyID = @C AND EmployeeID = @E
            )
            INSERT INTO dbo.AccessPermissions (CompanyID, DivisionID, DepartmentID, EmployeeID, LocationScope)
            VALUES (@C, @D, @Dep, @E, 'single')";

        await connection.ExecuteAsync(new CommandDefinition(sql,
            new { C = companyId, D = divValue, Dep = depValue, E = employeeId },
            cancellationToken: ct));
    }

    public async Task UpdateAccessColumnsAsync(
        string companyId, string divisionId, string departmentId,
        string employeeId, IReadOnlyDictionary<string, bool> columnValues,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(companyId))
            throw new ArgumentException("Company ID cannot be null or empty.", nameof(companyId));

        if (string.IsNullOrWhiteSpace(employeeId))
            throw new ArgumentException("Employee ID cannot be null or empty.", nameof(employeeId));

        if (columnValues is null || columnValues.Count == 0) return;

        var sets = columnValues
            .Where(kv => IsValidColumnName(kv.Key))
            .Select(kv => $"[{kv.Key}] = {(kv.Value ? 1 : 0)}")
            .ToList();

        if (sets.Count == 0) return;

        using var connection = _factory.Create();
        await connection.OpenAsync(ct);

        var hasDiv = !string.IsNullOrWhiteSpace(divisionId);
        var hasDep = !string.IsNullOrWhiteSpace(departmentId);

        var sql = $@"
            UPDATE dbo.AccessPermissions
            SET {string.Join(", ", sets)}
            WHERE CompanyID = @C AND EmployeeID = @E" +
            (hasDiv ? " AND DivisionID = @D" : string.Empty) +
            (hasDep ? " AND DepartmentID = @Dep" : string.Empty);

        await connection.ExecuteAsync(new CommandDefinition(sql,
            new { C = companyId, D = divisionId, Dep = departmentId, E = employeeId },
            cancellationToken: ct));
    }
}