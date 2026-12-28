using AttendanceBioAPI.Data.Auth;
using AttendanceBioApi.Data.Database;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using Dapper;
using Microsoft.Data.SqlClient;

namespace AttendanceBioAPI.Data.Repo;

/// <summary>
/// Roles live in the existing ERP tables: dbo.Roles, dbo.Users.RoleId and dbo.RoleAccessPermission.
/// This app's permissions are the dbo.MainMenu rows with Controller = 'AttendanceBio';
/// rows belonging to ERP menus are never changed here.
/// </summary>
public class RoleRepository : IRoleRepository
{
    private readonly ISqlConnectionFactory _factory;
    private readonly ITenantScope _scope;

    public RoleRepository(ISqlConnectionFactory factory, ITenantScope scope)
    {
        _factory = factory;
        _scope = scope;
    }

    private const string InScope =
        "r.CompanyID = @CompanyId AND r.DivisionID = @DivisionId AND r.DepartmentID = @DepartmentId";

    private const string SameRole = """
        p.CompanyID = r.CompanyID AND p.DivisionID = r.DivisionID
        AND p.DepartmentID = r.DepartmentID AND p.RoleId = r.RoleId
        """;

    private static readonly string SelectRoles = $"""
        SELECT CAST(r.RoleId AS nvarchar(20)) AS RoleID, r.CompanyID, ISNULL(r.RoleName, '') AS RoleName,
               r.Description, r.HierarchyLevel,
               CAST(1 AS bit) AS IsActive,
               (SELECT COUNT(*) FROM dbo.Users u
                WHERE u.CompanyID = r.CompanyID AND u.DivisionID = r.DivisionID
                  AND u.DepartmentID = r.DepartmentID AND u.RoleId = r.RoleId) AS UserCount,
               CAST(CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.RoleAccessPermission p
                        INNER JOIN dbo.MainMenu m ON m.MenuId = p.MenuId
                        WHERE {SameRole} AND ISNULL(m.Controller, '') <> 'AttendanceBio')
                    THEN 1 ELSE 0 END AS bit) AS HasOtherAccess
        FROM dbo.Roles r
        WHERE {InScope}
        """;

    private static readonly string SelectRolePermissions = $"""
        SELECT CAST(r.RoleId AS nvarchar(20)) AS RoleID, m.Action AS PermissionKey
        FROM dbo.Roles r
        INNER JOIN dbo.RoleAccessPermission p ON {SameRole}
        INNER JOIN dbo.MainMenu m ON m.MenuId = p.MenuId AND m.Controller = 'AttendanceBio'
        WHERE {InScope}
        """;

    private object Scope(string companyId) => new
    {
        CompanyId = companyId,
        _scope.DivisionId,
        _scope.DepartmentId
    };

    private DynamicParameters RoleParameters(string companyId, int roleId)
    {
        var parameters = new DynamicParameters(Scope(companyId));
        parameters.Add("RoleId", roleId);
        return parameters;
    }

    private async Task<SqlConnection> OpenAsync(CancellationToken ct)
    {
        var connection = _factory.Create();
        await connection.OpenAsync(ct);
        return connection;
    }

    private async Task<List<Role>> ReadRolesAsync(string companyId, CancellationToken ct)
    {
        using var connection = await OpenAsync(ct);

        var roles = (await connection.QueryAsync<Role>(new CommandDefinition(
            SelectRoles + " ORDER BY r.RoleName", Scope(companyId), cancellationToken: ct))).ToList();

        var permissions = (await connection.QueryAsync<(string RoleID, string PermissionKey)>(new CommandDefinition(
                SelectRolePermissions, Scope(companyId), cancellationToken: ct)))
            .ToLookup(p => p.RoleID, p => p.PermissionKey);

        foreach (var role in roles)
            role.Permissions = permissions[role.RoleID].Distinct().OrderBy(p => p).ToList();

        // Roles that only serve something else in the database, and that nobody here holds, are not ours.
        roles.RemoveAll(r => r.HasOtherAccess && r.Permissions.Count == 0 && r.UserCount == 0);

        return roles;
    }

    public async Task<IReadOnlyList<Role>> GetRolesByCompanyAsync(
        string companyId, bool activeOnly = true, CancellationToken ct = default) =>
        await ReadRolesAsync(companyId, ct);

    public async Task<Role?> GetRoleAsync(string companyId, string roleId, CancellationToken ct = default) =>
        (await ReadRolesAsync(companyId, ct)).FirstOrDefault(r => r.RoleID == roleId);

    public async Task<string> CreateRoleAsync(
        string companyId, string roleName, string? description,
        IEnumerable<string> permissionKeys, int? hierarchyLevel = null, CancellationToken ct = default)
    {
        using var connection = await OpenAsync(ct);
        using var transaction = connection.BeginTransaction();

        var roleId = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            INSERT INTO dbo.Roles (CompanyID, DivisionID, DepartmentID, RoleName, Description, HierarchyLevel)
            VALUES (@CompanyId, @DivisionId, @DepartmentId, @RoleName, @Description, @HierarchyLevel);
            SELECT CAST(SCOPE_IDENTITY() AS int);
            """,
            new { CompanyId = companyId, _scope.DivisionId, _scope.DepartmentId, RoleName = roleName, Description = description, HierarchyLevel = hierarchyLevel },
            transaction, cancellationToken: ct));

        await WritePermissionsAsync(connection, transaction, companyId, roleId, permissionKeys, ct);
        transaction.Commit();

        return roleId.ToString();
    }

    // Replaces only this app's rows for the role.
    private async Task WritePermissionsAsync(
        SqlConnection connection, SqlTransaction transaction,
        string companyId, int roleId, IEnumerable<string> permissionKeys, CancellationToken ct)
    {
        var parameters = RoleParameters(companyId, roleId);
        parameters.Add("Keys", permissionKeys.Distinct(StringComparer.OrdinalIgnoreCase).ToArray());

        await connection.ExecuteAsync(new CommandDefinition("""
            DELETE p
            FROM dbo.RoleAccessPermission p
            INNER JOIN dbo.MainMenu m ON m.MenuId = p.MenuId AND m.Controller = 'AttendanceBio'
            WHERE p.CompanyID = @CompanyId AND p.DivisionID = @DivisionId
              AND p.DepartmentID = @DepartmentId AND p.RoleId = @RoleId;

            INSERT INTO dbo.RoleAccessPermission
                (CompanyID, DivisionID, DepartmentID, RoleId, MenuId, CanInsert, CanUpdate, CanDelete)
            SELECT @CompanyId, @DivisionId, @DepartmentId, @RoleId, MIN(m.MenuId), 0, 0, 0
            FROM dbo.MainMenu m
            WHERE m.Controller = 'AttendanceBio' AND m.Action IN @Keys
            GROUP BY m.Action;
            """, parameters, transaction, cancellationToken: ct));
    }

    // A null argument leaves that value as it is.
    public async Task<bool> UpdateRoleAsync(
        string companyId, string roleId, string? roleName = null, string? description = null,
        bool? isActive = null, int? hierarchyLevel = null, CancellationToken ct = default)
    {
        var role = await GetRoleAsync(companyId, roleId, ct);
        if (role is null)
            return false;

        var rename = !string.IsNullOrWhiteSpace(roleName) && roleName != role.RoleName;
        if (rename && role.HasOtherAccess)
            throw new ArgumentException("This role has other access in the database and cannot be renamed.");

        using var connection = await OpenAsync(ct);
        var parameters = RoleParameters(companyId, int.Parse(role.RoleID));
        parameters.Add("RoleName", rename ? roleName : null);
        parameters.Add("Description", description);
        parameters.Add("HierarchyLevel", hierarchyLevel);

        await connection.ExecuteAsync(new CommandDefinition($"""
            UPDATE r SET RoleName = ISNULL(@RoleName, r.RoleName),
                         Description = ISNULL(@Description, r.Description),
                         HierarchyLevel = ISNULL(@HierarchyLevel, r.HierarchyLevel)
            FROM dbo.Roles r WHERE {InScope} AND r.RoleId = @RoleId
            """, parameters, cancellationToken: ct));

        return true;
    }

    public async Task<bool> UpdateRolePermissionsAsync(
        string companyId, string roleId, IEnumerable<string> permissionKeys, CancellationToken ct = default)
    {
        if (!await RoleExistsAsync(companyId, roleId, ct: ct))
            return false;

        using var connection = await OpenAsync(ct);
        using var transaction = connection.BeginTransaction();
        await WritePermissionsAsync(connection, transaction, companyId, int.Parse(roleId), permissionKeys, ct);
        transaction.Commit();

        return true;
    }

    public async Task<bool> DeleteRoleAsync(string companyId, string roleId, CancellationToken ct = default)
    {
        var role = await GetRoleAsync(companyId, roleId, ct);
        if (role is null)
            return false;

        if (role.HasOtherAccess)
            throw new ArgumentException("This role has other access in the database and cannot be deleted.");

        using var connection = await OpenAsync(ct);
        var parameters = RoleParameters(companyId, int.Parse(role.RoleID));

        var inUse = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT (SELECT COUNT(*) FROM dbo.Users
                    WHERE CompanyID = @CompanyId AND DivisionID = @DivisionId
                      AND DepartmentID = @DepartmentId AND RoleId = @RoleId)
                 + (SELECT COUNT(*) FROM dbo.RoleLocationScopes WHERE RoleId = @RoleId)
            """, parameters, cancellationToken: ct));

        if (inUse > 0)
            throw new ArgumentException("This role is still assigned to users or locations. Reassign them first.");

        using var transaction = connection.BeginTransaction();
        await WritePermissionsAsync(
            connection, transaction, companyId, int.Parse(role.RoleID), Array.Empty<string>(), ct);
        await connection.ExecuteAsync(new CommandDefinition(
            $"DELETE r FROM dbo.Roles r WHERE {InScope} AND r.RoleId = @RoleId",
            parameters, transaction, cancellationToken: ct));
        transaction.Commit();

        return true;
    }

    public async Task<IReadOnlyList<Role>> GetEmployeeRolesAsync(
        string companyId, string employeeId, CancellationToken ct = default)
    {
        using var connection = await OpenAsync(ct);

        var roleId = await connection.ExecuteScalarAsync<int?>(new CommandDefinition(
            "SELECT TOP 1 RoleId FROM dbo.Users WHERE CompanyID = @CompanyId AND Username = @Username",
            new { CompanyId = companyId, Username = employeeId }, cancellationToken: ct));

        return (await ReadRolesAsync(companyId, ct))
            .Where(r => r.RoleID == roleId?.ToString())
            .ToList();
    }

    // The ERP gives each user a single role (Users.RoleId).
    public async Task<int> AssignEmployeeRolesAsync(
        string companyId, string employeeId, IEnumerable<string> roleIds, CancellationToken ct = default)
    {
        var roles = roleIds.Distinct().ToList();
        if (roles.Count > 1)
            throw new ArgumentException("A user can have only one role.");

        using var connection = await OpenAsync(ct);

        using var transaction = connection.BeginTransaction();

        await connection.ExecuteAsync(new CommandDefinition($"""
            UPDATE dbo.Users SET RoleId = @RoleId
            WHERE CompanyID = @CompanyId AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId AND Username = @Username;

            {LoginEmployeeSync.Sql()}
            """,
            new
            {
                RoleId = roles.Count == 0 ? (int?)null : int.Parse(roles[0]),
                CompanyId = companyId,
                _scope.DivisionId,
                _scope.DepartmentId,
                Username = employeeId
            }, transaction, cancellationToken: ct));

        transaction.Commit();

        return roles.Count;
    }

    public async Task<IReadOnlySet<string>> GetEmployeeEffectivePermissionsAsync(
        string companyId, string employeeId, CancellationToken ct = default) =>
        await GetActiveRolePermissionsAsync(companyId, employeeId, ct);

    // Uses the user's own division and department, so it needs no signed-in scope.
    public async Task<IReadOnlySet<string>> GetActiveRolePermissionsAsync(
        string companyId, string employeeId, CancellationToken ct = default)
    {
        using var connection = await OpenAsync(ct);

        var sql = $"""
            SELECT DISTINCT m.Action
            FROM dbo.Users u
            INNER JOIN dbo.Roles r ON r.CompanyID = u.CompanyID AND r.DivisionID = u.DivisionID
                AND r.DepartmentID = u.DepartmentID AND r.RoleId = u.RoleId
            INNER JOIN dbo.RoleAccessPermission p ON {SameRole}
            INNER JOIN dbo.MainMenu m ON m.MenuId = p.MenuId AND m.Controller = 'AttendanceBio'
            WHERE u.CompanyID = @CompanyId AND u.Username = @Username
            """;

        var keys = await connection.QueryAsync<string>(new CommandDefinition(
            sql, new { CompanyId = companyId, Username = employeeId }, cancellationToken: ct));

        return keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public async Task<bool> RoleExistsAsync(
        string companyId, string roleId, bool activeOnly = true, CancellationToken ct = default) =>
        int.TryParse(roleId, out _) && await GetRoleAsync(companyId, roleId, ct) is not null;

    public async Task<bool> EmployeeExistsAsync(string companyId, string employeeId, CancellationToken ct = default)
    {
        using var connection = await OpenAsync(ct);

        return await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(1) FROM dbo.Users
            WHERE CompanyID = @CompanyId AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId AND Username = @Username
            """,
            new { CompanyId = companyId, _scope.DivisionId, _scope.DepartmentId, Username = employeeId },
            cancellationToken: ct)) > 0;
    }
}
