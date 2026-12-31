using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Service.Payroll;

namespace AttendanceBioAPI.Service.Interfaces;

public sealed record PaymentDetailsInput
{
    public string? BankName { get; init; }
    public string? AccountNumber { get; init; }
    public string? AccountName { get; init; }
    public decimal AnnualRent { get; init; }
    public string? Tin { get; init; }
    public string? Pfa { get; init; }
    public string? RsaPin { get; init; }
    public string? NhfNumber { get; init; }
    public string? TaxState { get; init; }
}

public sealed record PaymentChange(
    int Id, string EmployeeId, string EmployeeName, string SubmittedBy, DateTime SubmittedAt,
    IReadOnlyList<ChangeLine> Lines, string WaitingFor, bool CanDecide, bool CanCancel);

public sealed record PaymentDetailsView(
    PaymentDetailsRow Details, bool CanEdit, IReadOnlyList<string> Pfas, PaymentChange? Pending,
    IReadOnlyList<TaxState> TaxStates);

public interface IPaymentDetailsService
{
    Task<PaymentDetailsView?> GetAsync(string employeeId);

    /// <summary>Saves reference numbers now; sends bank and rent changes for approval. Null when not found.</summary>
    Task<string?> SaveAsync(string employeeId, PaymentDetailsInput input);

    Task<IReadOnlyList<PaymentChange>> GetPendingChangesAsync();
    Task<string> DecideAsync(int id, bool approve, string? comment);
    Task CancelAsync(int id);
}
