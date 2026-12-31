namespace AttendanceBioAPI.Service.Reports;

public sealed record LoanReportRow
{
    public string EmployeeId { get; init; } = string.Empty;
    public string EmployeeName { get; init; } = string.Empty;
    public string LoanType { get; init; } = string.Empty;
    public decimal Principal { get; init; }
    public decimal TotalRepayable { get; init; }
    public decimal Installment { get; init; }
    public decimal Paid { get; init; }
    public decimal Remaining { get; init; }
    public string Completion { get; init; } = string.Empty;
}

/// <summary>Active staff loans and balances, A4 landscape.</summary>
public sealed class StaffLoansReport : ScheduleReport<LoanReportRow>
{
    public StaffLoansReport(ReportHeading heading, IReadOnlyList<LoanReportRow> rows) : base(
        heading, "Active staff loans", true, rows,
        [
            ScheduleColumn<LoanReportRow>.Words("Employee", 18, l => l.EmployeeName),
            ScheduleColumn<LoanReportRow>.Words("ID", 8, l => l.EmployeeId),
            ScheduleColumn<LoanReportRow>.Words("Loan type", 12, l => l.LoanType),
            ScheduleColumn<LoanReportRow>.Sum("Principal", 11, l => l.Principal),
            ScheduleColumn<LoanReportRow>.Sum("Repayable", 11, l => l.TotalRepayable),
            ScheduleColumn<LoanReportRow>.Sum("Monthly", 10, l => l.Installment),
            ScheduleColumn<LoanReportRow>.Sum("Paid to date", 11, l => l.Paid),
            ScheduleColumn<LoanReportRow>.Sum("Remaining", 11, l => l.Remaining),
            ScheduleColumn<LoanReportRow>.Words("Completes", 9, l => l.Completion)
        ])
    {
    }
}
