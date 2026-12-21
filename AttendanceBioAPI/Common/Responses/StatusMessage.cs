namespace AttendanceBioApi.Common.Responses;

public class StatusMessage<T>
{
    public string Status { get; set; } = string.Empty;

    public string Code { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public T? Data { get; set; }

    public int? Total { get; set; }

    public int? Page { get; set; }

    public int? Limit { get; set; }
}