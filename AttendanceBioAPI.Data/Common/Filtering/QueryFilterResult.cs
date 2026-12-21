namespace AttendanceBioAPI.Data.Common.Filtering;

public class QueryFilterResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];

    public int Total { get; init; }

    public int Page { get; init; }

    public int Limit { get; init; }
}