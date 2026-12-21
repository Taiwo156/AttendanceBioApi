namespace AttendanceBioApi.Models;

public class LeaveBalance
{
    public string CompanyId { get; set; } = string.Empty;
    public string DivisionId { get; set; } = string.Empty;
    public string DepartmentId { get; set; } = string.Empty;
    public string EmployeeId { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string LeaveTypeId { get; set; } = string.Empty;
    public string LeaveTypeDescription { get; set; } = string.Empty;
    public int Year { get; set; }
    public int EntitledDays { get; set; }
    public int CarriedOverDays { get; set; }
    public int UsedDays { get; set; }
    public int PendingDays { get; set; }
    public int RemainingDays { get; set; }
}