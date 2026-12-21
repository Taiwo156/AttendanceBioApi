using AttendanceBioApi.Models.Requests;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Models.Requests;
using Dapper;

namespace AttendanceBioAPI.Data.Common.Filtering;

public class QueryFilterBuilder
{
    public QueryFilterConfiguration Configure(
        Action<QueryFilterConfiguration> configure)
    {
        var configuration =
            new QueryFilterConfiguration();

        configure(configuration);

        return configuration;
    }

    public string BuildWhereClause(
        ListFilterRequest request,
        QueryFilterConfiguration configuration,
        DynamicParameters parameters)
    {
        return QueryFilterSql.BuildWhereClause(
            request,
            configuration,
            parameters);
    }

    public string BuildOrderBy(
        ListFilterRequest request,
        QueryFilterConfiguration configuration)
    {
        return QueryFilterSql.BuildOrderBy(
            request,
            configuration);
    }

    public string BuildPagination(
        ListFilterRequest request,
        DynamicParameters parameters)
    {
        return QueryFilterSql.BuildPagination(
            request,
            parameters);
    }
}