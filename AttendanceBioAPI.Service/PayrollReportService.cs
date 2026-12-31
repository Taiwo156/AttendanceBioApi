using System.Text.Json;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Payroll;
using AttendanceBioAPI.Service.Reports;
using DevExpress.XtraReports.UI;
using Microsoft.AspNetCore.Http;

namespace AttendanceBioAPI.Service;

/// <summary>Payslips, the bank payment schedule and statutory schedules, from approved payroll only.</summary>
public class PayrollReportService : IPayrollReportService
{
    private const string Missing = "NOT SET";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IPayrollRunRepository _runs;
    private readonly IWorkflowRepository _people;
    private readonly ICurrentUserService _current;
    private readonly IAuditLogService _auditLog;
    private readonly IHttpContextAccessor _http;

    public PayrollReportService(
        IPayrollRunRepository runs, ICurrentUserService current, IAuditLogService auditLog, IHttpContextAccessor http,
        IWorkflowRepository people)
    {
        _people = people;
        _runs = runs;
        _current = current;
        _auditLog = auditLog;
        _http = http;
    }

    private Tenant Tenant => new(_current.CompanyId, _current.DivisionId, _current.DepartmentId);

    public async Task<IReadOnlyList<MyPayslip>> GetMyPayslipsAsync() =>
        (await _runs.GetApprovedSlipsAsync(Tenant, await _people.GetEmployeeIdAsync(Tenant, _current.Username)))
            .Select(s => new MyPayslip(s.RunId, s.PeriodMonth, s.GrossPay, s.NetPay)).ToList();

    public async Task<ReportFile?> MyPayslipAsync(int runId) =>
        await PayslipAsync(runId, await _people.GetEmployeeIdAsync(Tenant, _current.Username));

    public async Task<ReportFile?> PayslipAsync(int runId, string employeeId)
    {
        if (string.IsNullOrWhiteSpace(employeeId))
            return null;

        var history = await _runs.GetApprovedSlipsAsync(Tenant, employeeId);
        var slip = history.FirstOrDefault(s => s.RunId == runId);
        if (slip is null)
            return null;

        var staff = (await _runs.GetStaffPayDetailsAsync(Tenant)).FirstOrDefault(s =>
            string.Equals(s.EmployeeId, slip.EmployeeId, StringComparison.OrdinalIgnoreCase));
        var report = new PayslipReport(await HeadingAsync(slip.PeriodMonth), Document(slip, history, staff));

        var safeName = string.Concat(slip.EmployeeId.Where(char.IsLetterOrDigit));
        return new ReportFile(Export(report), $"payslip-{safeName}-{slip.PeriodMonth:yyyy-MM}.pdf");
    }

    public async Task<ReportFile?> BankScheduleAsync(int runId, string format)
    {
        var slips = await _runs.GetApprovedSlipsAsync(Tenant, runId: runId);
        if (slips.Count == 0)
            return null;

        var staff = await StaffAsync();
        var month = slips[0].PeriodMonth;
        var lines = slips
            .Select(s => (Slip: s, Staff: staff.GetValueOrDefault(s.EmployeeId)))
            .OrderBy(x => PayDetails.Text(x.Staff?.BankName)).ThenBy(x => x.Slip.EmployeeName)
            .ToList();

        ReportFile file;
        if (format == "pdf")
        {
            var rows = lines.Select(x => new BankLine(
                x.Slip.EmployeeId,
                x.Slip.EmployeeName,
                PayDetails.Text(x.Staff?.BankName) ?? Missing,
                SortCode(x.Staff),
                PayDetails.Text(x.Staff?.AccountNo) ?? Missing,
                PayDetails.Text(x.Staff?.AccountName) ?? x.Slip.EmployeeName,
                x.Slip.NetPay)).ToList();

            file = new ReportFile(
                Export(PayrollSchedules.Bank(await HeadingAsync(month), rows)), $"bank-schedule-{month:yyyy-MM}.pdf");
        }
        else
        {
            // A bulk upload is rejected over one bad line, so only payable lines go in. The run screen lists the rest.
            var rows = lines
                .Where(x => x.Slip.NetPay > 0 && PayDetails.BankIssue(x.Staff) is null)
                .Select((x, i) => new object?[]
                {
                    i + 1, PayDetails.Text(x.Staff!.AccountNo), PayDetails.Text(x.Staff.AccountName) ?? x.Slip.EmployeeName, PayDetails.Text(x.Staff.BankName),
                    SortCode(x.Staff), x.Slip.NetPay, $"Salary {month:MMM yyyy} {x.Slip.EmployeeId}"
                })
                .ToList();
            if (rows.Count == 0)
                throw new ArgumentException("Nobody in this run has a bank name and a 10-digit account number.");

            string[] headers = ["S/N", "Account Number", "Account Name", "Bank Name", "Sort Code", "Amount", "Narration"];
            file = new ReportFile(
                format == "csv" ? TableExport.Csv(headers, rows) : TableExport.Excel("Bank payments", headers, rows, false),
                $"bank-upload-{month:yyyy-MM}.{format}");
        }

        // Full account numbers leave the system here, so the download is recorded.
        await AuditAsync(runId, $"DownloadBankSchedule ({format})");
        return file;
    }

    public async Task<ReportFile?> StatutoryScheduleAsync(int runId, string kind, string format)
    {
        var slips = await _runs.GetApprovedSlipsAsync(Tenant, runId: runId);
        if (slips.Count == 0)
            return null;

        var staff = await StaffAsync();
        var month = slips[0].PeriodMonth;
        var people = slips.Select(s => (
            Slip: s,
            Staff: staff.GetValueOrDefault(s.EmployeeId),
            Result: JsonSerializer.Deserialize<Payslip>(s.PayslipJson, Json)!.Result)).ToList();

        // Each schedule lists only those with something to remit, sorted by the body it is paid to.
        var paye = people.Where(p => kind == "paye" && p.Result.Paye > 0)
            .Select(p => new PayeLine(
                TaxStates.Label(p.Staff?.TaxState) ?? Missing, p.Slip.EmployeeId, p.Slip.EmployeeName,
                PayDetails.Text(p.Staff?.Tin) ?? Missing, p.Result.GrossPay, p.Result.Paye))
            .OrderBy(l => l.State).ThenBy(l => l.EmployeeName).ToList();
        // Voluntary contributions are remitted to the same PFA as the statutory 8%.
        var pension = people
            .Where(p => kind == "pension" && p.Result.Pension + p.Result.VoluntaryPension + p.Result.EmployerPension > 0)
            .Select(p => new PensionLine(
                PayDetails.Text(p.Staff?.PfaName) ?? Missing, p.Slip.EmployeeId, p.Slip.EmployeeName,
                PayDetails.Text(p.Staff?.RsaPin) ?? Missing,
                p.Result.Pension + p.Result.VoluntaryPension, p.Result.EmployerPension))
            .OrderBy(l => l.Pfa).ThenBy(l => l.EmployeeName).ToList();
        var nhf = people.Where(p => kind == "nhf" && p.Result.Nhf > 0)
            .Select(p => new NhfLine(
                p.Slip.EmployeeId, p.Slip.EmployeeName, PayDetails.Text(p.Staff?.NhfNumber) ?? Missing, p.Result.Nhf))
            .OrderBy(l => l.EmployeeName).ToList();

        if (paye.Count + pension.Count + nhf.Count == 0)
            throw new ArgumentException("There is nothing to remit on this schedule for this month.");

        var name = $"{kind}-schedule-{month:yyyy-MM}.{format}";
        byte[] content;
        if (format == "pdf")
        {
            var heading = await HeadingAsync(month);
            content = Export(kind switch
            {
                "paye" => PayrollSchedules.Paye(heading, paye),
                "pension" => PayrollSchedules.Pension(heading, pension),
                _ => PayrollSchedules.Nhf(heading, nhf)
            });
        }
        else
        {
            var (headers, table) = kind switch
            {
                "paye" => Table(paye),
                "pension" => Table(pension),
                _ => Table(nhf)
            };
            content = format == "csv" ? TableExport.Csv(headers, table) : TableExport.Excel(kind.ToUpperInvariant(), headers, table, true);
        }

        // Tax numbers and pension PINs leave the system here.
        await AuditAsync(runId, $"DownloadSchedule ({kind}, {format})");
        return new ReportFile(content, name);
    }

    private static (string[] Headers, List<object?[]> Rows) Table(List<PayeLine> lines) =>
        (["PAYE State", "Employee ID", "Employee Name", "TIN", "Monthly Gross", "PAYE"],
            lines.Select(l => new object?[] { l.State, l.EmployeeId, l.EmployeeName, l.Tin, l.MonthlyGross, l.Paye }).ToList());

    private static (string[] Headers, List<object?[]> Rows) Table(List<PensionLine> lines) =>
        (["PFA", "Employee ID", "Employee Name", "RSA PIN", "Employee Contribution", "Employer Contribution", "Total"],
            lines.Select(l => new object?[] { l.Pfa, l.EmployeeId, l.EmployeeName, l.RsaPin, l.Employee, l.Employer, l.Total })
                .ToList());

    private static (string[] Headers, List<object?[]> Rows) Table(List<NhfLine> lines) =>
        (["Employee ID", "Employee Name", "NHF Number", "NHF Contribution"],
            lines.Select(l => new object?[] { l.EmployeeId, l.EmployeeName, l.NhfNumber, l.Contribution }).ToList());

    private async Task<ReportHeading> HeadingAsync(DateTime month)
    {
        var company = await _runs.GetLetterheadAsync(Tenant);
        var address = string.Join(", ", new[] { company?.Address1, company?.Address2, company?.City, company?.State }
            .Where(part => !string.IsNullOrWhiteSpace(part)));
        return new ReportHeading(company?.Name ?? _current.CompanyId, address, month);
    }

    private async Task<Dictionary<string, StaffPayDetails>> StaffAsync() =>
        (await _runs.GetStaffPayDetailsAsync(Tenant)).ToDictionary(s => s.EmployeeId, StringComparer.OrdinalIgnoreCase);

    // The column is numeric and uses 0 for "none".
    private static string? SortCode(StaffPayDetails? staff) =>
        PayDetails.Text(staff?.SortCode) is { } code && code != "0" ? code : null;

    private Task AuditAsync(int runId, string action) => _auditLog.LogPermissionChangeAsync(
        _http.HttpContext!.User, _current.CompanyId, $"payroll:run:{runId}", action);

    private static PayslipDocument Document(
        ApprovedSlipRow slip, IReadOnlyList<ApprovedSlipRow> history, StaffPayDetails? staff)
    {
        static Payslip Read(ApprovedSlipRow row) => JsonSerializer.Deserialize<Payslip>(row.PayslipJson, Json)!;

        var payslip = Read(slip);
        var result = payslip.Result;
        // Year to date covers the runs approved in this app for the same year, up to this month.
        var year = history
            .Where(s => s.PeriodMonth.Year == slip.PeriodMonth.Year && s.PeriodMonth <= slip.PeriodMonth)
            .Select(s => Read(s).Result).ToList();
        var account = PayDetails.Text(staff?.AccountNo);

        return new PayslipDocument
        {
            Reference = $"PR{slip.RunId:D5}",
            PaidOn = slip.ApprovedAt ?? slip.PeriodMonth,
            EmployeeName = slip.EmployeeName,
            EmployeeId = slip.EmployeeId,
            Designation = PayDetails.Text(staff?.Designation),
            Department = PayDetails.Text(slip.Department),
            Branch = PayDetails.Text(staff?.Branch),
            BankName = PayDetails.Text(staff?.BankName),
            MaskedAccount = account is null ? null : "******" + account[^Math.Min(4, account.Length)..],
            Earnings = payslip.Earnings.Select(l => new PayItem(l.Name, l.Amount)).ToList(),
            Deductions = new PayItem[]
                {
                    new("PAYE tax", result.Paye), new("Pension", result.Pension),
                    new("Voluntary pension", result.VoluntaryPension), new("National Housing Fund", result.Nhf),
                    new("Health insurance", result.Nhis)
                }
                .Where(d => d.Amount != 0)
                .Concat(payslip.Deductions.Select(l => new PayItem(l.Name, l.Amount)))
                .ToList(),
            Gross = result.GrossPay,
            TotalDeductions = result.TotalDeductions,
            Net = result.NetPay,
            Paye = result.Paye,
            AnnualGross = result.AnnualGross,
            AnnualPension = result.Pension * 12,
            AnnualChargeable = result.AnnualChargeableIncome,
            AnnualTax = result.AnnualTax,
            EmployerContributions =
            [
                new("Pension", result.EmployerPension), new("NSITF", result.Nsitf), new("ITF", result.Itf)
            ],
            EmployerCost = result.EmployerCost,
            YearToDate = new YearToDate(
                year.Sum(r => r.GrossPay), year.Sum(r => r.Paye), year.Sum(r => r.Pension), year.Sum(r => r.Nhf),
                year.Sum(r => r.NetPay))
        };
    }

    private static byte[] Export(XtraReport report)
    {
        using (report)
        {
            using var stream = new MemoryStream();
            report.ExportToPdf(stream);
            return stream.ToArray();
        }
    }
}
