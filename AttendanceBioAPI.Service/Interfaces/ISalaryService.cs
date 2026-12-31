using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Service.Payroll;

namespace AttendanceBioAPI.Service.Interfaces;

public sealed record ComponentInfo(string Code, string Name, string Kind, bool Taxable, bool Pensionable, bool NhfBase);
public sealed record NewComponent(string Code, string Name, string Kind);

public sealed record SalaryListItem(
    string EmployeeId, string Name, string? Department, bool IsSetUp,
    decimal GrossPay, decimal Paye, decimal NetPay, decimal EmployerCost, bool HasPendingChange,
    string? Rejection);

public sealed record SalaryDetail(
    string EmployeeId, string Name, string? Department, DateTime? HireDate, bool CanEdit,
    IReadOnlyList<PayLine> Earnings, IReadOnlyList<PayLine> Deductions, IReadOnlyList<PayLine> IgnoredDeductions,
    TaxProfile Profile, PayResult Result, IReadOnlyList<SalaryHistoryEntry> History,
    SalaryChange? Pending);

public sealed record ChangeLine(string Item, string From, string To);

public sealed record SalaryChange(
    int Id, string EmployeeId, string EmployeeName, string SubmittedBy, DateTime SubmittedAt, string? Note,
    decimal CurrentGross, decimal ProposedGross, decimal CurrentNet, decimal ProposedNet,
    IReadOnlyList<ChangeLine> Lines, string WaitingFor, bool CanDecide, bool CanCancel,
    string Currency);

public enum SaveOutcome { NotFound, Submitted }

public sealed record SalaryInput
{
    public IReadOnlyList<PayLine> Earnings { get; init; } = [];
    public IReadOnlyList<PayLine> Deductions { get; init; } = [];
    public TaxProfile Profile { get; init; } = new();
    public string? Note { get; init; }
}

public sealed record NetTargetInput
{
    public decimal TargetNet { get; init; }
    public IReadOnlyList<PayLine> Split { get; init; } = [];      // code and percentage
    public IReadOnlyList<PayLine> Deductions { get; init; } = [];
    public TaxProfile Profile { get; init; } = new();
}

public sealed record SolvedSalary(IReadOnlyList<PayLine> Earnings, PayResult Result);

public sealed record StructureLine(string Code, decimal? Percent, decimal? Amount);
public sealed record SalaryStructure(string Id, string Name, bool Editable, IReadOnlyList<StructureLine> Lines);
public sealed record StructureInput(string Name, IReadOnlyList<StructureLine> Lines);

public interface ISalaryService
{
    Task<PayrollRules> GetRulesAsync();
    Task SaveRulesAsync(PayrollRules rules);

    Task<IReadOnlyList<ComponentInfo>> GetComponentsAsync();
    Task AddComponentAsync(NewComponent component);

    Task<IReadOnlyList<SalaryListItem>> GetSalariesAsync();
    Task<SalaryDetail?> GetSalaryAsync(string employeeId);
    Task<PayResult> PreviewAsync(SalaryInput input);
    Task<SolvedSalary> SolveForNetAsync(NetTargetInput input);

    /// <summary>Submits the change. Nothing is applied until a second person approves it.</summary>
    Task<SaveOutcome> SaveSalaryAsync(string employeeId, SalaryInput input);

    /// <summary>Waiting changes the signed-in user can decide or submitted.</summary>
    Task<IReadOnlyList<SalaryChange>> GetPendingChangesAsync();
    Task<string> DecideChangeAsync(int id, bool approve, string? comment);
    Task CancelChangeAsync(int id);

    Task<IReadOnlyList<WorkflowStep>> GetApprovalStepsAsync();
    Task SaveApprovalStepsAsync(IReadOnlyList<WorkflowStep> steps);

    Task<IReadOnlyList<SalaryStructure>> GetStructuresAsync();
    Task SaveStructureAsync(string? id, StructureInput input);
    Task DeleteStructureAsync(string id);
}
