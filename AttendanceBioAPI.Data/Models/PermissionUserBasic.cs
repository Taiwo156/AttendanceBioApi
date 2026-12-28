namespace AttendanceBioAPI.Data.Models;

public class PermissionUserBasic
{
    public string Username { get; set; } = string.Empty;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
}