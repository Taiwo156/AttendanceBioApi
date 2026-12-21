using AttendanceBioApi.Data.Database;
using AttendanceBioApi.Models;
using AttendanceBioApi.Models.Auth;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models.Requests;
using Dapper;

namespace AttendanceBioAPI.Data.Repo;

public class EmployeeStatusRepository : IEmployeeStatusRepository
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;
    private readonly QueryFilterBuilder _queryFilterBuilder;

    public EmployeeStatusRepository(
        ISqlConnectionFactory sqlConnectionFactory,
        QueryFilterBuilder queryFilterBuilder)
    {
        _sqlConnectionFactory = sqlConnectionFactory;
        _queryFilterBuilder = queryFilterBuilder;
    }

    public async Task<QueryFilterResult<EmployeeStatus>> GetAllAsync(
        ListFilterRequest request,
        AuthenticatedUser loggedInUser,
        CancellationToken cancellationToken = default)
    {
        using var connection = _sqlConnectionFactory.Create();

        await connection.OpenAsync(cancellationToken);

        var configuration = _queryFilterBuilder.Configure(config =>
        {
            config
                .Alias("s")

                .Map(
                    nameof(EmployeeStatus.EmployeeStatusId),
                    "EmployeeStatusID")

                .Map(
                    nameof(EmployeeStatus.EmployeeStatusDescription),
                    "EmployeeStatusDescription")

                .Search(
                    nameof(EmployeeStatus.EmployeeStatusId),
                    nameof(EmployeeStatus.EmployeeStatusDescription))

                .Filter(
                    nameof(EmployeeStatus.EmployeeStatusId),
                    nameof(EmployeeStatus.EmployeeStatusDescription))

                .Sort(
                    nameof(EmployeeStatus.EmployeeStatusId),
                    nameof(EmployeeStatus.EmployeeStatusDescription));
        });

        var parameters = new DynamicParameters();

        // Existing user/company restrictions
        parameters.Add(
            "CompanyId",
            loggedInUser.CompanyId);

        parameters.Add(
            "DivisionId",
            loggedInUser.DivisionId);

        parameters.Add(
            "DepartmentId",
            loggedInUser.DepartmentId);

        // Dynamic filters
        var whereClause =
            _queryFilterBuilder.BuildWhereClause(
                request,
                configuration,
                parameters);

        // Sorting
        var orderBy =
            _queryFilterBuilder.BuildOrderBy(
                request,
                configuration);

        if (string.IsNullOrWhiteSpace(orderBy))
        {
            orderBy =
                " ORDER BY s.EmployeeStatusDescription ASC";
        }

        // Count

        var countSql = $"""
            SELECT COUNT(*)
            FROM dbo.PayrollEmployeeStatus s
            WHERE s.CompanyID = @CompanyId
              AND s.DivisionID = @DivisionId
              AND s.DepartmentID = @DepartmentId
            {whereClause}
            """;

        var total =
            await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    countSql,
                    parameters,
                    cancellationToken: cancellationToken));

        // Pagination

        var pagination =
            _queryFilterBuilder.BuildPagination(
                request,
                parameters);

        // Data

        var sql = $"""
            SELECT
                s.EmployeeStatusID AS EmployeeStatusId,
                s.EmployeeStatusDescription AS EmployeeStatusDescription

            FROM dbo.PayrollEmployeeStatus s

            WHERE s.CompanyID = @CompanyId
              AND s.DivisionID = @DivisionId
              AND s.DepartmentID = @DepartmentId

            {whereClause}
            {orderBy}
            {pagination}
            """;

        var statuses =
            await connection.QueryAsync<EmployeeStatus>(
                new CommandDefinition(
                    sql,
                    parameters,
                    cancellationToken: cancellationToken));

        return new QueryFilterResult<EmployeeStatus>
        {
            Items = statuses.ToList(),
            Total = total,
            Page = request.Page,
            Limit = request.Limit
        };
    }
}