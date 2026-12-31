namespace AttendanceBioAPI.Service.Interfaces;

public sealed record MyPayslip(int RunId, DateTime PeriodMonth, decimal GrossPay, decimal NetPay);
public sealed record ReportFile(byte[] Content, string FileName);

public interface IPayrollReportService
{
    Task<IReadOnlyList<MyPayslip>> GetMyPayslipsAsync();

    /// <summary>The signed-in employee's own payslip. Null when there is none.</summary>
    Task<ReportFile?> MyPayslipAsync(int runId);

    /// <summary>Any employee's payslip from an approved run, for people with payroll access.</summary>
    Task<ReportFile?> PayslipAsync(int runId, string employeeId);

    /// <summary>PDF for signing, or a csv/xlsx bank upload of the payable lines. Null when the run is not approved.</summary>
    Task<ReportFile?> BankScheduleAsync(int runId, string format);

    /// <summary>The paye, pension or nhf schedule of an approved run, as pdf, xlsx or csv.</summary>
    Task<ReportFile?> StatutoryScheduleAsync(int runId, string kind, string format);
}
