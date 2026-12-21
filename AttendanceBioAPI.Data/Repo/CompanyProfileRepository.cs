using AttendanceBioApi.Data.Database;
using AttendanceBioApi.Data.Models;
using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models.Requests;
using Dapper;

namespace AttendanceBioAPI.Data.Repo;

public class CompanyProfileRepository : ICompanyProfileRepository
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;
    private readonly QueryFilterBuilder _queryFilterBuilder; 

    public CompanyProfileRepository(
        ISqlConnectionFactory sqlConnectionFactory,
        QueryFilterBuilder queryFilterBuilder) 
    {
        _sqlConnectionFactory = sqlConnectionFactory;
        _queryFilterBuilder = queryFilterBuilder; 
    }

    private const string SelectSql = @"
        SELECT
            CompanyID AS CompanyId,
            DivisionID AS DivisionId,
            DepartmentID AS DepartmentId,
            CompanyName,
            CompanyAddress1,
            CompanyCity,
            CompanyState,
            CompanyCountry,
            FedTaxID,
            CompanyEmail,
            CompanyPhone,
            CompanyWebAddress,
            CompanyLogoUrl,
            CompanyLogoFilename,
            CurrencyID
        FROM dbo.Companies
        WHERE CompanyID = @CompanyId
          AND DivisionID = @DivisionId
          AND DepartmentID = @DepartmentId";

    public async Task<CompanyProfile?> GetAsync(
        string companyId, string divisionId, string departmentId,
        CancellationToken ct = default)
    {
        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync(ct);

        return await connection.QuerySingleOrDefaultAsync<CompanyProfile>(
            new CommandDefinition(SelectSql, new
            {
                CompanyId = companyId,
                DivisionId = divisionId,
                DepartmentId = departmentId
            }, cancellationToken: ct));
    }

    public async Task UpdateAsync(CompanyProfile p, CancellationToken ct = default)
    {
        const string sql = @"
            UPDATE dbo.Companies
            SET CompanyName = @CompanyName,
                CompanyAddress1 = @CompanyAddress1,
                CompanyCity = @CompanyCity,
                CompanyState = @CompanyState,
                CompanyCountry = @CompanyCountry,
                FedTaxID = @FedTaxID,
                CompanyEmail = @CompanyEmail,
                CompanyPhone = @CompanyPhone,
                CompanyWebAddress = @CompanyWebAddress,
                CompanyLogoUrl = @CompanyLogoUrl,
                CompanyLogoFilename = @CompanyLogoFilename,
                CurrencyID = @CurrencyID,
                LastEditDate = GETUTCDATE()
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId";

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync(ct);

        await connection.ExecuteAsync(
            new CommandDefinition(sql, p, cancellationToken: ct));
    }

    public async Task<QueryFilterResult<CompanyProfile>> GetAllCompaniesAsync(
    ListFilterRequest request, CancellationToken ct = default)
    {
        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync(ct);

        var parameters = new DynamicParameters();

        // Define what columns the backend allows searching and sorting on
        var config = _queryFilterBuilder.Configure(c => c
            .Alias("c")
            .Search("CompanyID", "CompanyName", "CompanyEmail")
            .Sort("CompanyName", "CompanyID")
        );

        var where = _queryFilterBuilder.BuildWhereClause(request, config, parameters);
        var orderBy = _queryFilterBuilder.BuildOrderBy(request, config);

        if (string.IsNullOrWhiteSpace(orderBy))
            orderBy = " ORDER BY c.CompanyName ASC";

        var pagination = _queryFilterBuilder.BuildPagination(request, parameters);

        var sql = $"""
        SELECT 
            c.CompanyID AS CompanyId,
            c.CompanyName,
            c.CompanyEmail
        FROM dbo.Companies c
        WHERE 1 = 1
        {where}
        {orderBy}
        {pagination};
        """;

        var items = (await connection.QueryAsync<CompanyProfile>(
            new CommandDefinition(sql, parameters, cancellationToken: ct))).ToList();

        var countSql = $"""
        SELECT COUNT(*)
        FROM dbo.Companies c
        WHERE 1 = 1
        {where};
        """;

        var total = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(countSql, parameters, cancellationToken: ct));

        return new QueryFilterResult<CompanyProfile>
        {
            Items = items,
            Total = total,
            Page = request.Page,
            Limit = request.Limit
        };
    }

    public async Task CreateCompanyAsync(CreateCompanyRequest request, CancellationToken ct = default)
    {
        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync(ct);
        using var transaction = connection.BeginTransaction();

        try
        {
            const string companySql = @"
            INSERT INTO dbo.Companies 
                (CompanyID, DivisionID, DepartmentID, CompanyName, CompanyEmail, TenantId, CreationDate)
            VALUES 
                (@CompanyId, 'DEFAULT', 'DEFAULT', @CompanyName, @CompanyEmail, NEWID(), GETUTCDATE())";
            await connection.ExecuteAsync(companySql, request, transaction);

            const string standardSql = @"
            INSERT INTO dbo.PayrollHRPayrollCompanyStandard 
                (CompanyID, DivisionID, DepartmentID, CompanyStdID, TaxFiscalYear, WorkingDays)
            VALUES 
                (@CompanyId, 'DEFAULT', 'DEFAULT', NEWID(), YEAR(GETDATE()), 22)";
            await connection.ExecuteAsync(standardSql, request, transaction);

            
            const string userSql = @"
            INSERT INTO dbo.Users 
                (UserID, CompanyID, DivisionID, DepartmentID, Username, PasswordHash, Email, Role, IsActive)
            VALUES 
                (NEWID(), @CompanyId, 'DEFAULT', 'DEFAULT', @AdminUsername, @AdminPassword, @CompanyEmail, 'Admin', 1)";

            await connection.ExecuteAsync(userSql, request, transaction);

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
}