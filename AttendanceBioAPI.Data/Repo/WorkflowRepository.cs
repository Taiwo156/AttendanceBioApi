using AttendanceBioApi.Data.Database;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using Dapper;

namespace AttendanceBioAPI.Data.Repo;

public class WorkflowRepository : IWorkflowRepository
{
    private const string InTenant =
        "CompanyID = @CompanyId AND DivisionID = @DivisionId AND DepartmentID = @DepartmentId";

    private readonly ISqlConnectionFactory _factory;

    public WorkflowRepository(ISqlConnectionFactory factory) => _factory = factory;

    public async Task<IReadOnlyList<WorkflowStep>> GetStepsAsync(Tenant tenant, string requestType)
    {
        using var connection = _factory.Create();

        return (await connection.QueryAsync<WorkflowStep>($"""
            SELECT StepNo, ApproverType, ApproverValue, MinDays
            FROM dbo.WorkflowSteps
            WHERE {InTenant} AND RequestType = @RequestType
            ORDER BY StepNo
            """, new { tenant.CompanyId, tenant.DivisionId, tenant.DepartmentId, RequestType = requestType })).ToList();
    }

    public async Task SaveStepsAsync(Tenant tenant, string requestType, IReadOnlyList<WorkflowStep> steps)
    {
        using var connection = _factory.Create();
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();

        await connection.ExecuteAsync(
            $"DELETE FROM dbo.WorkflowSteps WHERE {InTenant} AND RequestType = @RequestType",
            new { tenant.CompanyId, tenant.DivisionId, tenant.DepartmentId, RequestType = requestType }, transaction);

        for (var i = 0; i < steps.Count; i++)
        {
            await connection.ExecuteAsync("""
                INSERT INTO dbo.WorkflowSteps
                    (CompanyID, DivisionID, DepartmentID, RequestType, StepNo, ApproverType, ApproverValue, MinDays)
                VALUES
                    (@CompanyId, @DivisionId, @DepartmentId, @RequestType, @StepNo, @ApproverType, @ApproverValue, @MinDays)
                """,
                new
                {
                    tenant.CompanyId, tenant.DivisionId, tenant.DepartmentId, RequestType = requestType,
                    StepNo = i + 1, steps[i].ApproverType, steps[i].ApproverValue, steps[i].MinDays
                }, transaction);
        }

        transaction.Commit();
    }

    public async Task<IReadOnlyList<RequestStep>> GetRequestStepsAsync(
        Tenant tenant, string requestType, IReadOnlyCollection<string> requestIds)
    {
        if (requestIds.Count == 0)
            return Array.Empty<RequestStep>();

        using var connection = _factory.Create();
        var steps = new List<RequestStep>();

        // Chunked to stay under SQL Server's parameter limit.
        foreach (var ids in requestIds.Chunk(1000))
        {
            steps.AddRange(await connection.QueryAsync<RequestStep>($"""
                SELECT Id, RequestId, StepNo, ApproverType, ApproverValue, Status, DecidedBy, DecidedAt, Comment
                FROM dbo.WorkflowRequestSteps
                WHERE {InTenant} AND RequestType = @RequestType AND RequestId IN @Ids
                ORDER BY RequestId, StepNo
                """,
                new { tenant.CompanyId, tenant.DivisionId, tenant.DepartmentId, RequestType = requestType, Ids = ids }));
        }

        return steps;
    }

    public async Task ReplaceRequestStepsAsync(
        Tenant tenant, string requestType, string requestId, IReadOnlyList<WorkflowStep> steps)
    {
        using var connection = _factory.Create();
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();

        await connection.ExecuteAsync(
            $"DELETE FROM dbo.WorkflowRequestSteps WHERE {InTenant} AND RequestType = @RequestType AND RequestId = @RequestId",
            new { tenant.CompanyId, tenant.DivisionId, tenant.DepartmentId, RequestType = requestType, RequestId = requestId },
            transaction);

        for (var i = 0; i < steps.Count; i++)
        {
            await connection.ExecuteAsync("""
                INSERT INTO dbo.WorkflowRequestSteps
                    (CompanyID, DivisionID, DepartmentID, RequestType, RequestId, StepNo, ApproverType, ApproverValue, Status)
                VALUES
                    (@CompanyId, @DivisionId, @DepartmentId, @RequestType, @RequestId, @StepNo, @ApproverType, @ApproverValue, 'Pending')
                """,
                new
                {
                    tenant.CompanyId, tenant.DivisionId, tenant.DepartmentId, RequestType = requestType,
                    RequestId = requestId, StepNo = i + 1, steps[i].ApproverType, steps[i].ApproverValue
                }, transaction);
        }

        transaction.Commit();
    }

    public async Task<bool> DecideStepAsync(int id, string status, string decidedBy, string? comment)
    {
        using var connection = _factory.Create();

        return await connection.ExecuteScalarAsync<int>("""
            UPDATE dbo.WorkflowRequestSteps
            SET Status = @Status, DecidedBy = @DecidedBy, DecidedAt = GETDATE(), Comment = @Comment
            WHERE Id = @Id AND Status = 'Pending';
            SELECT @@ROWCOUNT;
            """, new { Id = id, Status = status, DecidedBy = decidedBy, Comment = comment }) > 0;
    }

    public async Task ReopenStepAsync(int id)
    {
        using var connection = _factory.Create();

        await connection.ExecuteAsync("""
            UPDATE dbo.WorkflowRequestSteps
            SET Status = 'Pending', DecidedBy = NULL, DecidedAt = NULL, Comment = NULL
            WHERE Id = @Id
            """, new { Id = id });
    }

    public async Task SkipPendingAsync(Tenant tenant, string requestType, string requestId)
    {
        using var connection = _factory.Create();

        await connection.ExecuteAsync($"""
            UPDATE dbo.WorkflowRequestSteps SET Status = 'Skipped'
            WHERE {InTenant} AND RequestType = @RequestType AND RequestId = @RequestId AND Status = 'Pending'
            """,
            new { tenant.CompanyId, tenant.DivisionId, tenant.DepartmentId, RequestType = requestType, RequestId = requestId });
    }

    public async Task<IReadOnlySet<string>> GetSameAsAsync(Tenant tenant, string name)
    {
        using var connection = _factory.Create();

        var names = await connection.QueryAsync<string?>($"""
            DECLARE @People TABLE (Name nvarchar(100));
            INSERT INTO @People VALUES (@Name);
            INSERT INTO @People
            SELECT v.Name FROM dbo.PayrollEmployees e
            CROSS APPLY (VALUES (e.EmployeeID), (e.EmployeeUserName)) v(Name)
            WHERE e.CompanyID = @CompanyId AND e.DivisionID = @DivisionId AND e.DepartmentID = @DepartmentId
              AND (e.EmployeeID = @Name OR e.EmployeeUserName = @Name);
            SELECT Name FROM @People
            UNION
            SELECT CAST(u.Id AS nvarchar(100)) FROM dbo.Users u
            WHERE u.CompanyID = @CompanyId AND u.DivisionID = @DivisionId AND u.DepartmentID = @DepartmentId
              AND u.Username IN (SELECT Name FROM @People);
            """, new { tenant.CompanyId, tenant.DivisionId, tenant.DepartmentId, Name = name });

        return names.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public async Task<string> GetEmployeeIdAsync(Tenant tenant, string username)
    {
        using var connection = _factory.Create();

        return await connection.ExecuteScalarAsync<string?>($"""
            SELECT TOP 1 EmployeeID FROM dbo.PayrollEmployees
            WHERE {InTenant} AND (EmployeeID = @Name OR EmployeeUserName = @Name)
            ORDER BY CASE WHEN EmployeeID = @Name THEN 0 ELSE 1 END
            """, new { tenant.CompanyId, tenant.DivisionId, tenant.DepartmentId, Name = username }) ?? username;
    }

    public async Task<IReadOnlyList<ApproverLogin>> GetActiveLoginsAsync(Tenant tenant)
    {
        using var connection = _factory.Create();

        return (await connection.QueryAsync<ApproverLogin>($"""
            SELECT Username,
                   ISNULL(NULLIF(LTRIM(RTRIM(ISNULL(FirstName, '') + ' ' + ISNULL(LastName, ''))), ''), Username) AS Name,
                   RoleId
            FROM dbo.Users
            WHERE {InTenant} AND Active = 1
            ORDER BY Name
            """, tenant)).ToList();
    }

    public async Task<IReadOnlyList<string>> GetRoleIdsWithPermissionAsync(Tenant tenant, string permission)
    {
        using var connection = _factory.Create();

        return (await connection.QueryAsync<string>("""
            SELECT DISTINCT CAST(p.RoleId AS nvarchar(20))
            FROM dbo.RoleAccessPermission p
            INNER JOIN dbo.MainMenu m ON m.MenuId = p.MenuId AND m.Controller = 'AttendanceBio'
            WHERE p.CompanyID = @CompanyId AND p.DivisionID = @DivisionId AND p.DepartmentID = @DepartmentId
              AND m.Action = @Permission
            """, new { tenant.CompanyId, tenant.DivisionId, tenant.DepartmentId, Permission = permission })).ToList();
    }

    public async Task<IReadOnlyList<ApproverRole>> GetRolesAsync(Tenant tenant)
    {
        using var connection = _factory.Create();

        return (await connection.QueryAsync<ApproverRole>($"""
            SELECT CAST(RoleId AS nvarchar(20)) AS Id, ISNULL(RoleName, '') AS Name
            FROM dbo.Roles
            WHERE {InTenant}
            ORDER BY RoleName
            """, tenant)).ToList();
    }
}
