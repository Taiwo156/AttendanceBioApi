namespace AttendanceBioApi.Models;

public class Employee
{
    public string CompanyId { get; set; } = string.Empty;
    public string DivisionId { get; set; } = string.Empty;
    public string DepartmentId { get; set; } = string.Empty;
    public string EmployeeId { get; set; } = string.Empty;

    public string? EmployeeTypeId { get; set; }
    public string? EmployeeUserName { get; set; }

    public string? EmployeeName { get; set; }
    public string? EmployeeFirstname { get; set; }
    public string? EmployeeOthername { get; set; }

    public string? EmployeeEmailAddress { get; set; }
    public string? EmployeePhone { get; set; }

    public string? EmployeeDepartmentId { get; set; }
    public string? Department { get; set; }

    public DateTime? HireDate { get; set; }
    public DateTime? Birthday { get; set; }

    public string? GenderId { get; set; }
    public string? DesignationId { get; set; }

    public string? BranchCode { get; set; }
    public string? EmployeeBiometricId { get; set; }

    public bool? ActiveYN { get; set; }
    public string? LineManagerEmployeeId { get; set; }
    public string? LineManagerName { get; set; }
}