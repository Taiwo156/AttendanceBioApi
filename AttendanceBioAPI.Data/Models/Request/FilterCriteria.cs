namespace AttendanceBioApi.Models.Requests;

public class FilterCriteria
{
    public string ColumnName { get; set; } = string.Empty;

    public string Operation { get; set; } = "Equals";

    public string Value { get; set; } = string.Empty;
}