using System.Globalization;
using AttendanceBioAPI.Data.Models.Requests;
using Dapper;

namespace AttendanceBioAPI.Data.Common.Filtering;

public static class QueryFilterSql
{
    public static string BuildWhereClause(
        ListFilterRequest request,
        QueryFilterConfiguration configuration,
        DynamicParameters parameters)
    {
        var conditions = new List<string>();

        foreach (var filter in request.Filters)
        {
            if (string.IsNullOrWhiteSpace(filter.ColumnName) ||
                string.IsNullOrWhiteSpace(filter.Operation))
            {
                continue;
            }

            if (!configuration.FilterColumns.Contains(filter.ColumnName))
                continue;

            var column = GetColumn(
                configuration,
                filter.ColumnName);

            var operation = filter.Operation.Trim();

            var parameterName =
                $"Filter_{SanitizeParameterName(filter.ColumnName)}_{parameters.ParameterNames.Count()}";

            switch (operation.ToLowerInvariant())
            {
                case "equals":
                case "equal":
                case "=":
                    AddParameter(
                        parameters,
                        parameterName,
                        filter.Value,
                        filter.ColumnName);

                    conditions.Add(
                        $"{column} = @{parameterName}");

                    break;

                case "notequals":
                case "not_equal":
                case "not equals":
                case "!=":
                case "<>":
                    AddParameter(
                        parameters,
                        parameterName,
                        filter.Value,
                        filter.ColumnName);

                    conditions.Add(
                        $"{column} <> @{parameterName}");

                    break;

                case "contains":
                    AddParameter(
                        parameters,
                        parameterName,
                        filter.Value,
                        filter.ColumnName,
                        $"%{filter.Value.Trim()}%");

                    conditions.Add(
                        $"{column} LIKE @{parameterName}");

                    break;

                case "startswith":
                case "starts with":
                    AddParameter(
                        parameters,
                        parameterName,
                        filter.Value,
                        filter.ColumnName,
                        $"{filter.Value.Trim()}%");

                    conditions.Add(
                        $"{column} LIKE @{parameterName}");

                    break;

                case "endswith":
                case "ends with":
                    AddParameter(
                        parameters,
                        parameterName,
                        filter.Value,
                        filter.ColumnName,
                        $"%{filter.Value.Trim()}");

                    conditions.Add(
                        $"{column} LIKE @{parameterName}");

                    break;

                case "greaterthan":
                case "greater than":
                case ">":
                    AddParameter(
                        parameters,
                        parameterName,
                        filter.Value,
                        filter.ColumnName);

                    conditions.Add(
                        $"{column} > @{parameterName}");

                    break;

                case "lessthan":
                case "less than":
                case "<":
                    AddParameter(
                        parameters,
                        parameterName,
                        filter.Value,
                        filter.ColumnName);

                    conditions.Add(
                        $"{column} < @{parameterName}");

                    break;

                case "greaterthanorequal":
                case "greater than or equal":
                case ">=":
                    AddParameter(
                        parameters,
                        parameterName,
                        filter.Value,
                        filter.ColumnName);

                    conditions.Add(
                        $"{column} >= @{parameterName}");

                    break;

                case "lessthanorequal":
                case "less than or equal":
                case "<=":
                    AddParameter(
                        parameters,
                        parameterName,
                        filter.Value,
                        filter.ColumnName);

                    conditions.Add(
                        $"{column} <= @{parameterName}");

                    break;

                case "isnull":
                case "is null":
                    conditions.Add(
                        $"{column} IS NULL");

                    break;

                case "isnotnull":
                case "is not null":
                    conditions.Add(
                        $"{column} IS NOT NULL");

                    break;

                default:
                    throw new ArgumentException(
                        $"Unsupported filter operation '{filter.Operation}'.");
            }
        }

        if (!string.IsNullOrWhiteSpace(request.Search) &&
            configuration.SearchColumns.Count > 0)
        {
            var searchConditions = new List<string>();

            var index = 0;

            foreach (var property in configuration.SearchColumns)
            {
                var column = GetColumn(
                    configuration,
                    property);

                var parameterName =
                    $"Search_{index++}";

                searchConditions.Add(
                    $"{column} LIKE @{parameterName}");

                parameters.Add(
                    parameterName,
                    $"%{request.Search.Trim()}%");
            }

            conditions.Add(
                $"({string.Join(" OR ", searchConditions)})");
        }

        if (conditions.Count == 0)
            return string.Empty;

        return " AND " +
               string.Join(" AND ", conditions);
    }

    public static string BuildOrderBy(
        ListFilterRequest request,
        QueryFilterConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(request.SortBy))
            return string.Empty;

        if (!configuration.SortColumns.Contains(
                request.SortBy))
        {
            return string.Empty;
        }

        var column = GetColumn(
            configuration,
            request.SortBy);

        var direction =
            string.Equals(
                request.SortOrder,
                "desc",
                StringComparison.OrdinalIgnoreCase)
                ? "DESC"
                : "ASC";

        return $" ORDER BY {column} {direction}";
    }

    public static string BuildPagination(
        ListFilterRequest request,
        DynamicParameters parameters)
    {
        var offset =
            (request.Page - 1) * request.Limit;

        parameters.Add(
            "Offset",
            offset);

        parameters.Add(
            "Limit",
            request.Limit);

        return """
               OFFSET @Offset ROWS
               FETCH NEXT @Limit ROWS ONLY
               """;
    }

    private static void AddParameter(
        DynamicParameters parameters,
        string parameterName,
        string value,
        string property,
        object? overrideValue = null)
    {
        if (overrideValue is not null)
        {
            parameters.Add(
                parameterName,
                overrideValue);

            return;
        }

        var convertedValue =
            ConvertFilterValue(
                value,
                property);

        parameters.Add(
            parameterName,
            convertedValue);
    }

    private static string GetColumn(
        QueryFilterConfiguration configuration,
        string property)
    {
        var column =
            configuration.ResolveColumn(property);

        if (!string.IsNullOrWhiteSpace(
                configuration.TableAlias))
        {
            return $"{configuration.TableAlias}.{column}";
        }

        return column;
    }

    private static object ConvertFilterValue(
        string value,
        string property)
    {
        value = value.Trim();

        if (property.Equals(
                "ActiveYN",
                StringComparison.OrdinalIgnoreCase))
        {
            return ParseBoolean(value);
        }

        if (bool.TryParse(
                value,
                out var boolValue))
        {
            return boolValue;
        }

        if (int.TryParse(
                value,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var intValue))
        {
            return intValue;
        }

        if (DateTime.TryParse(
                value,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var dateValue))
        {
            return dateValue;
        }

        return value;
    }

    private static bool ParseBoolean(
        string value)
    {
        if (bool.TryParse(
                value,
                out var result))
        {
            return result;
        }

        return value.ToLowerInvariant() switch
        {
            "1" => true,
            "0" => false,
            "yes" => true,
            "no" => false,

            _ => throw new ArgumentException(
                $"'{value}' is not a valid boolean value.")
        };
    }

    private static string SanitizeParameterName(
        string value)
    {
        return new string(
            value
                .Where(character =>
                    char.IsLetterOrDigit(character) ||
                    character == '_')
                .ToArray());
    }
}