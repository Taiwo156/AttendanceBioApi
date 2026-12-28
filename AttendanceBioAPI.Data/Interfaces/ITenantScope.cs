namespace AttendanceBioAPI.Data.Interfaces;

/// <summary>Division and department of the signed-in user; roles and audit rows are stored per scope.</summary>
public interface ITenantScope
{
    string DivisionId { get; }
    string DepartmentId { get; }
}
