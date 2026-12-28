namespace AttendanceBioAPI.Data.Models;

public class AccessUserSummary
{
    public string EmployeeId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool HasRecord { get; set; }
    public List<string> Permissions { get; set; } = new();
}