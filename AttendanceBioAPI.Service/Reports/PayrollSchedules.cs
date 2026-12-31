namespace AttendanceBioAPI.Service.Reports;

public sealed record BankLine(
    string EmployeeId, string EmployeeName, string BankName, string? SortCode, string AccountNumber,
    string AccountName, decimal NetPay);

public sealed record PayeLine(
    string State, string EmployeeId, string EmployeeName, string Tin, decimal MonthlyGross, decimal Paye);

public sealed record PensionLine(
    string Pfa, string EmployeeId, string EmployeeName, string RsaPin, decimal Employee, decimal Employer)
{
    public decimal Total => Employee + Employer;
}

public sealed record NhfLine(string EmployeeId, string EmployeeName, string NhfNumber, decimal Contribution);

/// <summary>The columns and grouping of each schedule. Lines are sorted by group before they are laid out.</summary>
public static class PayrollSchedules
{
    public static ScheduleReport<BankLine> Bank(ReportHeading heading, IReadOnlyList<BankLine> lines) => new(
        heading, "Bank payment schedule", true, lines,
        [
            ScheduleColumn<BankLine>.Words("Employee", 19, l => l.EmployeeName),
            ScheduleColumn<BankLine>.Words("Employee ID", 10, l => l.EmployeeId),
            ScheduleColumn<BankLine>.Words("Account name", 19, l => l.AccountName),
            ScheduleColumn<BankLine>.Words("Account number", 13, l => l.AccountNumber),
            ScheduleColumn<BankLine>.Words("Sort code", 9, l => l.SortCode),
            ScheduleColumn<BankLine>.Sum("Net pay (NGN)", 14, l => l.NetPay)
        ],
        l => l.BankName, ["Prepared by", "Checked by", "Approved by"]);

    public static ScheduleReport<PayeLine> Paye(ReportHeading heading, IReadOnlyList<PayeLine> lines) => new(
        heading, "PAYE tax schedule", false, lines,
        [
            ScheduleColumn<PayeLine>.Words("Employee", 28, l => l.EmployeeName),
            ScheduleColumn<PayeLine>.Words("Employee ID", 14, l => l.EmployeeId),
            ScheduleColumn<PayeLine>.Words("TIN", 16, l => l.Tin),
            ScheduleColumn<PayeLine>.Sum("Monthly Gross", 19, l => l.MonthlyGross),
            ScheduleColumn<PayeLine>.Sum("PAYE (NGN)", 17, l => l.Paye)
        ],
        l => l.State);

    public static ScheduleReport<PensionLine> Pension(ReportHeading heading, IReadOnlyList<PensionLine> lines) => new(
        heading, "Pension contribution schedule", true, lines,
        [
            ScheduleColumn<PensionLine>.Words("Employee", 26, l => l.EmployeeName),
            ScheduleColumn<PensionLine>.Words("Employee ID", 12, l => l.EmployeeId),
            ScheduleColumn<PensionLine>.Words("RSA PIN", 16, l => l.RsaPin),
            ScheduleColumn<PensionLine>.Sum("Employee (NGN)", 14, l => l.Employee),
            ScheduleColumn<PensionLine>.Sum("Employer (NGN)", 14, l => l.Employer),
            ScheduleColumn<PensionLine>.Sum("Total (NGN)", 14, l => l.Total)
        ],
        l => l.Pfa);

    public static ScheduleReport<NhfLine> Nhf(ReportHeading heading, IReadOnlyList<NhfLine> lines) => new(
        heading, "NHF remittance schedule", false, lines,
        [
            ScheduleColumn<NhfLine>.Words("Employee", 34, l => l.EmployeeName),
            ScheduleColumn<NhfLine>.Words("Employee ID", 18, l => l.EmployeeId),
            ScheduleColumn<NhfLine>.Words("NHF number", 22, l => l.NhfNumber),
            ScheduleColumn<NhfLine>.Sum("Contribution (NGN)", 20, l => l.Contribution)
        ]);
}
