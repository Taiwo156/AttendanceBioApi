namespace AttendanceBioAPI.Data.Common.Filtering;

public class QueryFilterConfiguration
{
    internal string TableAlias { get; private set; } = string.Empty;

    internal Dictionary<string, string> ColumnMappings { get; }
        = new(StringComparer.OrdinalIgnoreCase);

    internal HashSet<string> SearchColumns { get; }
        = new(StringComparer.OrdinalIgnoreCase);

    internal HashSet<string> FilterColumns { get; }
        = new(StringComparer.OrdinalIgnoreCase);

    internal HashSet<string> SortColumns { get; }
        = new(StringComparer.OrdinalIgnoreCase);

    public QueryFilterConfiguration Alias(string alias)
    {
        TableAlias = alias;
        return this;
    }

    public QueryFilterConfiguration Map(
        string propertyName,
        string columnName)
    {
        ColumnMappings[propertyName] = columnName;
        return this;
    }

    public QueryFilterConfiguration Search(
        params string[] properties)
    {
        foreach (var property in properties)
        {
            SearchColumns.Add(property);
        }

        return this;
    }

    public QueryFilterConfiguration Filter(
        params string[] properties)
    {
        foreach (var property in properties)
        {
            FilterColumns.Add(property);
        }

        return this;
    }

    public QueryFilterConfiguration Sort(
        params string[] properties)
    {
        foreach (var property in properties)
        {
            SortColumns.Add(property);
        }

        return this;
    }

    internal string ResolveColumn(string propertyName)
    {
        if (ColumnMappings.TryGetValue(
                propertyName,
                out var mappedColumn))
        {
            return mappedColumn;
        }

        return propertyName;
    }
}