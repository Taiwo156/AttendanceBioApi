using AttendanceBioApi.Data.Database;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using Dapper;

namespace AttendanceBioAPI.Data.Repo;

/// <summary>Access-control history, kept in the existing dbo.AuditTrail table.</summary>
public class AuditLogRepository : IAuditLogRepository
{
    private const string DocumentType = "AttendanceAccess";

    private const string Select = @"
        SELECT TOP (@Count)
            CAST(AuditID AS bigint) AS Id, EntryDate AS TimestampUtc, CompanyID AS CompanyId,
            EmployeeID AS ActorId, TransactionNumber AS ResourceId, FieldChanged AS Action,
            NewValue AS NewState
        FROM dbo.AuditTrail
        WHERE CompanyID = @CompanyId AND DocumentType = @DocumentType";

    private readonly ISqlConnectionFactory _factory;
    private readonly ITenantScope _scope;

    public AuditLogRepository(ISqlConnectionFactory factory, ITenantScope scope)
    {
        _factory = factory;
        _scope = scope;
    }

    // AuditTrail columns are narrow.
    private static string? Fit(string? value, int length) =>
        value is null || value.Length <= length ? value : value[..length];

    public async Task<long> CreateAsync(AuditLog entry, CancellationToken ct = default)
    {
        using var connection = _factory.Create();
        await connection.OpenAsync(ct);

        const string sql = @"
            INSERT INTO dbo.AuditTrail
                (CompanyID, DivisionID, DepartmentID, EmployeeID, EntryDate, EntryTime,
                 DocumentType, TransactionNumber, TableAffected, FieldChanged, NewValue)
            VALUES
                (@CompanyId, @DivisionId, @DepartmentId, @ActorId, GETDATE(), GETDATE(),
                 @DocumentType, @ResourceId, @ResourceType, @Action, @NewState);
            SELECT CAST(SCOPE_IDENTITY() AS bigint);";

        return await connection.ExecuteScalarAsync<long>(new CommandDefinition(sql, new
        {
            entry.CompanyId,
            _scope.DivisionId,
            _scope.DepartmentId,
            ActorId = Fit(entry.ActorId, 36),
            DocumentType,
            ResourceId = Fit(entry.ResourceId, 50),
            ResourceType = Fit(entry.ResourceType, 50),
            Action = Fit(entry.Action, 50),
            NewState = Fit(entry.NewState, 80)
        }, cancellationToken: ct));
    }

    public Task<IReadOnlyList<AuditLog>> GetRecentAsync(
        string companyId, int count, CancellationToken ct = default) =>
        QueryAsync(string.Empty, new { CompanyId = companyId, Count = count, DocumentType }, ct);

    public Task<IReadOnlyList<AuditLog>> GetByResourceAsync(
        string companyId, string resourceId, DateTime? fromUtc = null, DateTime? toUtc = null,
        int pageSize = 100, CancellationToken ct = default) =>
        QueryAsync(" AND TransactionNumber = @Value",
            new { CompanyId = companyId, Value = resourceId, Count = pageSize, DocumentType }, ct);

    public Task<IReadOnlyList<AuditLog>> GetByActorAsync(
        string companyId, string actorId, DateTime? fromUtc = null, DateTime? toUtc = null,
        int pageSize = 100, CancellationToken ct = default) =>
        QueryAsync(" AND EmployeeID = @Value",
            new { CompanyId = companyId, Value = actorId, Count = pageSize, DocumentType }, ct);

    private async Task<IReadOnlyList<AuditLog>> QueryAsync(string filter, object parameters, CancellationToken ct)
    {
        using var connection = _factory.Create();
        await connection.OpenAsync(ct);

        var rows = await connection.QueryAsync<AuditLog>(new CommandDefinition(
            Select + filter + " ORDER BY AuditID DESC", parameters, cancellationToken: ct));

        return rows.ToList();
    }
}
