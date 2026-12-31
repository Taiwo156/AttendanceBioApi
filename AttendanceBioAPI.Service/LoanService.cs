using System.Globalization;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Payroll;
using AttendanceBioAPI.Service.Reports;
using AttendanceBioAPI.Service.Security;
using Microsoft.AspNetCore.Http;

namespace AttendanceBioAPI.Service;

/// <summary>
/// Staff loans repaid through payroll. Maker and checker: neither the borrower nor whoever made the request
/// can approve it, and nobody can pause or settle their own loan.
/// </summary>
public class LoanService : ILoanService
{
    private const decimal MaxAmount = 1_000_000_000_000m;

    private readonly ILoanRepository _loans;
    private readonly IPayrollRunRepository _runs;
    private readonly IWorkflowRepository _people;
    private readonly ISalaryRepository _salaries;
    private readonly ISalaryService _setup;
    private readonly ICurrentUserService _current;
    private readonly IPermissionService _permissions;
    private readonly IAuditLogService _auditLog;
    private readonly IHttpContextAccessor _http;

    public LoanService(
        ILoanRepository loans, ISalaryRepository salaries, ISalaryService setup, ICurrentUserService current,
        IPermissionService permissions, IAuditLogService auditLog, IHttpContextAccessor http, IPayrollRunRepository runs,
        IWorkflowRepository people)
    {
        _people = people;
        _runs = runs;
        _loans = loans;
        _salaries = salaries;
        _setup = setup;
        _current = current;
        _permissions = permissions;
        _auditLog = auditLog;
        _http = http;
    }

    private Tenant Tenant => new(_current.CompanyId, _current.DivisionId, _current.DepartmentId);

    public Task<IReadOnlyList<LoanType>> GetTypesAsync() => _loans.GetTypesAsync(Tenant);

    public async Task SaveTypeAsync(LoanType type)
    {
        type.Name = (type.Name ?? string.Empty).Trim();
        if (type.Name.Length is 0 or > 40)
            throw new ArgumentException("Give the loan type a name of up to 40 characters.");
        if (type.MaxTenureMonths is < 1 or > 120)
            throw new ArgumentException("The longest tenure must be 1 to 120 months.");
        if (type.InterestRate is < 0 or > 100)
            throw new ArgumentException("The yearly interest rate must be 0 to 100.");
        if (type.MaxDeductionPercent is <= 0 or > 100)
            throw new ArgumentException("The deduction warning level must be above 0 and up to 100.");

        if (!await _loans.SaveTypeAsync(Tenant, type))
            throw new ArgumentException($"A loan type called {type.Name} already exists.");
        await AuditAsync($"loan:type:{type.Name}", "SaveLoanType");
    }

    public async Task<LoanOptions> GetOptionsAsync()
    {
        var others = Has(await GrantedAsync(), Permissions.LoansManage);
        var employees = others
            ? (await _salaries.GetEmployeesAsync(Tenant)).Select(e => new LoanEmployee(e.EmployeeId, e.Name)).ToList()
            : [];

        return new LoanOptions(
            (await _loans.GetTypesAsync(Tenant)).Where(t => t.Active).ToList(), employees, others,
            (await _setup.GetRulesAsync()).Currency);
    }

    public async Task<LoanPreview> PreviewAsync(LoanInput input)
    {
        var (_, _, _, preview) = await BuildAsync(input);
        return preview;
    }

    public async Task<int> RequestAsync(LoanInput input)
    {
        var (employee, type, start, preview) = await BuildAsync(input);
        var reason = input.Reason?.Trim();

        var id = await _loans.CreateAsync(Tenant, new StaffLoan
        {
            EmployeeId = employee,
            LoanTypeId = type.Id,
            Principal = preview.Principal,
            InterestRate = type.InterestRate,
            Interest = preview.Interest,
            TotalRepayable = preview.Total,
            TenureMonths = input.Months,
            MonthlyInstallment = preview.Installment,
            StartMonth = start,
            Reason = reason is { Length: > 500 } ? reason[..500] : reason,
            RequestedBy = _current.Username
        }, preview.Schedule)
            ?? throw new ArgumentException("This employee already has a loan request waiting for approval.");

        await AuditAsync($"loan:{id}", "RequestLoan");
        return id;
    }

    public async Task<IReadOnlyList<LoanSummary>> GetLoansAsync()
    {
        var granted = await GrantedAsync();
        var me = await MeAsync();
        var all = SeesAll(granted);
        return (await _loans.GetLoansAsync(Tenant))
            .Where(l => all || Mine(l, me))
            .Select(l => new LoanSummary(l, CanDecide(l, granted, me))).ToList();
    }

    public async Task<IReadOnlyList<LoanDetail>> GetAwaitingMeAsync()
    {
        var granted = await GrantedAsync();
        var me = await MeAsync();
        var waiting = new List<LoanDetail>();

        foreach (var loan in (await _loans.GetLoansAsync(Tenant, status: "PendingApproval"))
                     .Where(l => CanDecide(l, granted, me)))
            waiting.Add(await DescribeAsync(loan, granted, me));

        return waiting;
    }

    public async Task<LoanDetail?> GetLoanAsync(int id)
    {
        var loan = (await _loans.GetLoansAsync(Tenant, id)).FirstOrDefault();
        var granted = await GrantedAsync();

        var me = await MeAsync();

        return loan is null || !(SeesAll(granted) || Mine(loan, me)) ? null : await DescribeAsync(loan, granted, me);
    }

    public async Task<string> DecideAsync(int id, bool approve, string? comment)
    {
        var loan = await FindAsync(id);
        if (loan.Status != "PendingApproval")
            throw new ArgumentException("This request is no longer waiting.");
        if (!CanDecide(loan, await GrantedAsync(), await MeAsync()))
            throw new ArgumentException("You cannot approve or reject this loan.");

        comment = comment?.Trim() is { Length: > 500 } tooLong ? tooLong[..500] : comment?.Trim();

        if (!approve)
        {
            if (!await _loans.CloseRequestAsync(Tenant, id, "Rejected", _current.Username, comment))
                throw new ArgumentException("This request is no longer waiting.");
            await AuditAsync($"loan:{id}", "RejectLoan");
            return "Rejected.";
        }

        // A month whose payroll is already locked cannot take the first instalment, so it moves on.
        var start = Later(loan.StartMonth, ThisMonth());
        while (await _loans.HasRunAsync(Tenant, start, "Submitted", "Approved"))
            start = start.AddMonths(1);

        if (!await _loans.ApproveAsync(Tenant, id, _current.Username, comment, start))
            throw new ArgumentException("This request is no longer waiting.");

        await AuditAsync($"loan:{id}", "ApproveLoan");
        return $"Approved. The first deduction is in {start.ToString("MMMM yyyy", CultureInfo.InvariantCulture)}.";
    }

    public async Task WithdrawAsync(int id)
    {
        var loan = await FindAsync(id);
        if (!Mine(loan, await MeAsync()))
            throw new ArgumentException("Only the borrower or whoever made the request can withdraw it.");
        if (!await _loans.CloseRequestAsync(Tenant, id, "Cancelled", _current.Username, null))
            throw new ArgumentException("This request is no longer waiting.");

        await AuditAsync($"loan:{id}", "WithdrawLoan");
    }

    public async Task PauseAsync(int id, string month)
    {
        var loan = await FindAsync(id);
        var start = Month(month);
        var granted = await GrantedAsync();

        if (!Has(granted, Permissions.LoansManage) || (await MeAsync()).Contains(loan.EmployeeId))
            throw new ArgumentException("You cannot pause this loan.");
        if (await _loans.HasRunAsync(Tenant, start, "Approved"))
            throw new ArgumentException("That month's payroll is already approved.");
        if (await _loans.HasSubmittedRunAsync(Tenant, loan.EmployeeId, start))
            throw new ArgumentException("A payroll run for this employee is waiting for approval. Decide or withdraw it first.");
        if (!await _loans.PauseAsync(Tenant, id, start, _current.Username))
            throw new ArgumentException("This loan has no deduction due in that month.");

        await AuditAsync($"loan:{id}", $"PauseLoanMonth {month}");
    }

    public async Task PayOffAsync(int id, string note)
    {
        var loan = await FindAsync(id);
        note = (note ?? string.Empty).Trim();

        // Settling writes off the balance, so it takes an approver to confirm the money arrived.
        if (!Has(await GrantedAsync(), Permissions.LoansApprove) || (await MeAsync()).Contains(loan.EmployeeId))
            throw new ArgumentException("You cannot settle this loan.");
        if (note.Length is 0 or > 500)
            throw new ArgumentException("Say how the balance was paid, for example the receipt or transfer reference.");
        if (await _loans.HasSubmittedRunAsync(Tenant, loan.EmployeeId, new DateTime(1900, 1, 1)))
            throw new ArgumentException("A payroll run for this employee is waiting for approval. Decide or withdraw it first.");
        if (!await _loans.PayOffAsync(Tenant, id, $"Paid off {loan.RemainingBalance:#,##0.00}, recorded by {_current.Username}: {note}"))
            throw new ArgumentException("Only an active loan can be settled.");

        await AuditAsync($"loan:{id}", "PayOffLoan");
    }

    public async Task<ReportFile> ReportAsync(string format)
    {
        var loans = (await _loans.GetLoansAsync(Tenant, status: "Active"))
            .OrderBy(l => l.EmployeeName).ThenBy(l => l.Id).ToList();
        if (loans.Count == 0)
            throw new ArgumentException("There are no active loans.");

        var rows = loans.Select(l => new LoanReportRow
        {
            EmployeeId = l.EmployeeId,
            EmployeeName = l.EmployeeName,
            LoanType = l.LoanType,
            Principal = l.Principal,
            TotalRepayable = l.TotalRepayable,
            Installment = l.MonthlyInstallment,
            Paid = l.AmountPaid,
            Remaining = l.RemainingBalance,
            Completion = l.CompletionMonth?.ToString("MMM yyyy", CultureInfo.InvariantCulture) ?? string.Empty
        }).ToList();

        var name = $"active-staff-loans-{DateTime.Today:yyyy-MM-dd}.{format}";
        byte[] content;
        if (format == "pdf")
        {
            var company = await _runs.GetLetterheadAsync(Tenant);
            using var report = new StaffLoansReport(
                new ReportHeading(company?.Name ?? _current.CompanyId, string.Empty, DateTime.Today), rows);
            using var stream = new MemoryStream();
            report.ExportToPdf(stream);
            content = stream.ToArray();
        }
        else
        {
            string[] headers =
            [
                "Employee ID", "Employee Name", "Loan Type", "Principal", "Total Repayable", "Monthly Installment",
                "Paid to Date", "Remaining Balance", "Expected Completion"
            ];
            var table = rows.Select(r => new object?[]
            {
                r.EmployeeId, r.EmployeeName, r.LoanType, r.Principal, r.TotalRepayable, r.Installment, r.Paid,
                r.Remaining, r.Completion
            }).ToList();
            content = format == "csv"
                ? TableExport.Csv(headers, table)
                : TableExport.Excel("Active loans", headers, table, true);
        }

        await AuditAsync("loan:report", $"DownloadLoanReport ({format})");
        return new ReportFile(content, name);
    }

    private async Task<(string Employee, LoanType Type, DateTime Start, LoanPreview Preview)> BuildAsync(LoanInput input)
    {
        var granted = await GrantedAsync();
        var employee = string.IsNullOrWhiteSpace(input.EmployeeId)
            ? await _people.GetEmployeeIdAsync(Tenant, _current.Username)
            : input.EmployeeId.Trim();
        var manages = Has(granted, Permissions.LoansManage);

        if (!manages && !Has(granted, Permissions.LoansRequest))
            throw new ArgumentException("You cannot request loans.");
        if (!manages && !(await MeAsync()).Contains(employee))
            throw new ArgumentException("You can only request a loan for yourself.");

        var found = (await _salaries.GetEmployeesAsync(Tenant, employee)).FirstOrDefault()
            ?? throw new ArgumentException("There is no employee record to lend to.");
        var type = (await _loans.GetTypesAsync(Tenant)).FirstOrDefault(t => t.Id == input.LoanTypeId && t.Active)
            ?? throw new ArgumentException("Choose a loan type.");

        if (input.Months < 1 || input.Months > type.MaxTenureMonths)
            throw new ArgumentException($"{type.Name} can be repaid over 1 to {type.MaxTenureMonths} months.");
        var principal = Math.Round(input.Principal, 2);
        if (principal < input.Months || principal > MaxAmount)
            throw new ArgumentException("Enter the amount to borrow.");
        var start = Month(input.StartMonth);
        if (start < ThisMonth() || start > ThisMonth().AddMonths(12))
            throw new ArgumentException("Choose a first deduction month from this month to a year ahead.");

        var plan = LoanPlan.Build(principal, type.InterestRate, input.Months, start);

        return (found.EmployeeId, type, start, new LoanPreview(
            principal, plan.Interest, plan.Total, plan.Installment, plan.Schedule,
            await AffordAsync(found.EmployeeId, plan.Installment, type.MaxDeductionPercent, null),
            (await _setup.GetRulesAsync()).Currency));
    }

    private async Task<Affordability> AffordAsync(string employeeId, decimal proposed, decimal threshold, int? excluding)
    {
        var existing = (await _loans.GetLoansAsync(Tenant, forUser: employeeId))
            .Where(l => Same(l.EmployeeId, employeeId) && l.Id != excluding && l.Status is "Active" or "Paused")
            .Sum(l => l.MonthlyInstallment);

        var (earnings, deductions, _) = SalaryService.Sort(await _salaries.GetElementsAsync(Tenant, employeeId));
        if (earnings.Count == 0)
            return new Affordability(null, existing, proposed, null, null, threshold, false);

        var takeHome = PayrollCalculator.Calculate(
            await _setup.GetRulesAsync(), earnings, deductions,
            SalaryService.ToProfile((await _salaries.GetProfilesAsync(Tenant, employeeId)).FirstOrDefault())).NetPay;
        var percent = takeHome > 0 ? Math.Round((existing + proposed) / takeHome * 100m, 1) : 100m;

        return new Affordability(
            takeHome, existing, proposed, takeHome - existing - proposed, percent, threshold, percent > threshold);
    }

    private async Task<LoanDetail> DescribeAsync(
        StaffLoan loan, IReadOnlySet<string> granted, IReadOnlySet<string> me)
    {
        var pending = loan.Status == "PendingApproval";
        var active = loan.Status is "Active" or "Paused";
        var own = me.Contains(loan.EmployeeId);

        return new LoanDetail(
            loan, await _loans.GetScheduleAsync(loan.Id),
            pending || active
                ? await AffordAsync(loan.EmployeeId, loan.MonthlyInstallment, loan.MaxDeductionPercent, loan.Id)
                : null,
            (await _setup.GetRulesAsync()).Currency,
            CanDecide(loan, granted, me),
            pending && Mine(loan, me),
            active && !own && Has(granted, Permissions.LoansManage),
            active && !own && Has(granted, Permissions.LoansApprove));
    }

    private static bool CanDecide(StaffLoan loan, IReadOnlySet<string> granted, IReadOnlySet<string> me) =>
        loan.Status == "PendingApproval" && !Mine(loan, me) && Has(granted, Permissions.LoansApprove);

    private static bool Mine(StaffLoan loan, IReadOnlySet<string> me) =>
        me.Contains(loan.EmployeeId) || me.Contains(loan.RequestedBy);

    private Task<IReadOnlySet<string>> MeAsync() => _people.GetSameAsAsync(Tenant, _current.Username);

    private static bool SeesAll(IReadOnlySet<string> granted) =>
        Has(granted, Permissions.LoansView) || Has(granted, Permissions.LoansManage) ||
        Has(granted, Permissions.LoansApprove);

    private async Task<StaffLoan> FindAsync(int id) =>
        (await _loans.GetLoansAsync(Tenant, id)).FirstOrDefault()
        ?? throw new ArgumentException("That loan does not exist.");

    private static DateTime Month(string value) =>
        DateTime.TryParseExact(value, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var month)
            ? month
            : throw new ArgumentException("Choose a month.");

    private static DateTime ThisMonth() => new(DateTime.Today.Year, DateTime.Today.Month, 1);
    private static DateTime Later(DateTime a, DateTime b) => a > b ? a : b;

    private Task<IReadOnlySet<string>> GrantedAsync() => _permissions.GetUserPermissionsAsync(_http.HttpContext!.User);

    private static bool Has(IReadOnlySet<string> granted, string permission) =>
        granted.Contains(Permissions.All) || granted.Contains(permission);

    private static bool Same(string? a, string? b) => a is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private Task AuditAsync(string subject, string action) =>
        _auditLog.LogPermissionChangeAsync(_http.HttpContext!.User, _current.CompanyId, subject, action);
}
