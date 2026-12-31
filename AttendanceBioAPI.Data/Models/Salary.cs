namespace AttendanceBioAPI.Data.Models;

public class PayComponent
{
    public string Code { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string Kind { get; set; } = "P";   // P = earning, D = deduction
}

public class SalaryEmployee
{
    public string EmployeeId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Department { get; set; }
    public DateTime? HireDate { get; set; }
}

public class SalaryElement
{
    public string EmployeeId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Kind { get; set; } = "P";
    public decimal Amount { get; set; }
}

public class SalaryProfileRow
{
    public string EmployeeId { get; set; } = string.Empty;
    public decimal AnnualRent { get; set; }
    public bool PensionEnabled { get; set; }
    public bool NhfEnabled { get; set; }
    public decimal VoluntaryPension { get; set; }
    public decimal Nhis { get; set; }
    public decimal LifeAssurance { get; set; }
    public decimal MortgageInterest { get; set; }
}

public class SalaryHistoryEntry
{
    public int Id { get; set; }
    public string Status { get; set; } = "Approved";   // Pending, Approved, Rejected or Cancelled
    public string? DecidedBy { get; set; }
    public string? DecisionComment { get; set; }
    public DateTime ChangedAt { get; set; }
    public string ChangedBy { get; set; } = string.Empty;
    public decimal GrossPay { get; set; }
    public decimal NetPay { get; set; }
    public string? Note { get; set; }
}

public class SalaryChangeRow
{
    public int Id { get; set; }
    public string EmployeeId { get; set; } = string.Empty;
    public DateTime ChangedAt { get; set; }
    public string ChangedBy { get; set; } = string.Empty;
    public decimal GrossPay { get; set; }
    public decimal NetPay { get; set; }
    public string? Note { get; set; }
    public string SnapshotJson { get; set; } = string.Empty;
}

public class SalaryStructureRow
{
    public string StructureId { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string Code { get; set; } = string.Empty;
    public string? Basis { get; set; }
    public decimal? Percent { get; set; }
    public decimal? Amount { get; set; }
}
