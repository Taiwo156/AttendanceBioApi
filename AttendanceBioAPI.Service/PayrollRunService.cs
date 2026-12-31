using System.Globalization;
using System.Text.Json;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Payroll;
using AttendanceBioAPI.Service.Security;
using Microsoft.AspNetCore.Http;

namespace AttendanceBioAPI.Service;

/// <summary>
/// A month's payroll: Draft (calculate, add one-off items) → Submitted → Approved.
/// Approved payslips never change; they are posted to the existing payroll history tables.
/// </summary>
public class PayrollRunService : IPayrollRunService
{
    private const string Request = "Payroll";
    private const int FirstYear = 2026;   // the tax rules in use start in 2026
    private const string LoanCode = "STAFFLOAN";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IPayrollRunRepository _runs;
    private readonly ISalaryRepository _salaries;
    private readonly ISalaryService _setup;
    private readonly ILoanRepository _loans;
    private readonly IWorkflowRepository _workflows;
    private readonly ICurrentUserService _current;
    private readonly IPermissionService _permissions;
    private readonly IAuditLogService _auditLog;
    private readonly IHttpContextAccessor _http;

    public PayrollRunService(
        IPayrollRunRepository runs, ISalaryRepository salaries, ISalaryService setup, IWorkflowRepository workflows,
        ICurrentUserService current, IPermissionService permissions, IAuditLogService auditLog, IHttpContextAccessor http,
        ILoanRepository loans)
    {
        _loans = loans;
        _runs = runs;
        _salaries = salaries;
        _setup = setup;
        _workflows = workflows;
        _current = current;
        _permissions = permissions;
        _auditLog = auditLog;
        _http = http;
    }

    private Tenant Tenant => new(_current.CompanyId, _current.DivisionId, _current.DepartmentId);

    public Task<IReadOnlyList<PayrollRunRow>> GetRunsAsync() => _runs.GetRunsAsync(Tenant);

    public async Task<IReadOnlyList<PayrollRunRow>> GetAwaitingMeAsync()
    {
        var waiting = new List<PayrollRunRow>();

        foreach (var run in (await _runs.GetRunsAsync(Tenant)).Where(r => r.Status == "Submitted"))
        {
            if ((await RouteAsync(run)).CanDecide)
                waiting.Add(run);
        }

        return waiting;
    }

    public async Task<RunDetail?> GetRunAsync(int id)
    {
        var run = (await _runs.GetRunsAsync(Tenant, id)).FirstOrDefault();
        if (run is null)
            return null;

        var granted = await GrantedAsync();
        var manages = Has(granted, Permissions.PayrollManage);
        var route = run.Status == "Submitted" ? await RouteAsync(run) : null;

        // An approver without payroll access sees a run only while it is theirs to decide, or if they approved it.
        if (!manages && !Has(granted, Permissions.PayrollView) && route?.CanDecide != true &&
            !Same(run.ApprovedBy, _current.Username))
            return null;

        // Bank details are shown as they are today, so a fix clears the warning straight away.
        var staff = (await _runs.GetStaffPayDetailsAsync(Tenant))
            .ToDictionary(s => s.EmployeeId, StringComparer.OrdinalIgnoreCase);
        var employees = (await _runs.GetEmployeesAsync(id))
            .Select(e => new RunEmployee(
                e.EmployeeId, e.EmployeeName, e.Department, e.GrossPay, e.Paye, e.Deductions, e.NetPay,
                e.EmployerCost, JsonSerializer.Deserialize<Payslip>(e.PayslipJson, Json)!,
                PayDetails.BankIssue(staff.GetValueOrDefault(e.EmployeeId))))
            .ToList();

        var notIncluded = new List<string>();
        var pending = 0;
        if (run.Status == "Draft")
        {
            var paid = employees.Select(e => e.EmployeeId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            notIncluded = (await _salaries.GetEmployeesAsync(Tenant))
                .Where(e => !paid.Contains(e.EmployeeId)).Select(e => e.Name).ToList();
            pending = (await _salaries.GetPendingChangesAsync(Tenant)).Count;
        }

        return new RunDetail(
            run, (await _setup.GetRulesAsync()).Currency, employees, await _runs.GetAdjustmentsAsync(id),
            notIncluded, pending, route?.WaitingFor, route?.CanDecide ?? false,
            run.Status == "Submitted" && (Same(run.SubmittedBy, _current.Username) || granted.Contains(Permissions.All)),
            manages);
    }

    public async Task<int> CreateAsync(string month)
    {
        if (!DateTime.TryParseExact(month, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start))
            throw new ArgumentException("Choose the month to pay.");
        if (start.Year < FirstYear)
            throw new ArgumentException($"Payroll can be run from January {FirstYear}.");
        if (start > new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(1))
            throw new ArgumentException("You can run payroll up to next month.");
        if (await _runs.MonthHasOtherPayrollAsync(Tenant, start))
            throw new ArgumentException("Payroll for this month already exists in your payroll history.");

        var id = await _runs.CreateRunAsync(Tenant, start)
            ?? throw new ArgumentException("This month already has a payroll run.");

        await CalculateAsync(id);
        await AuditAsync(id, "CreatePayrollRun");
        return id;
    }

    public async Task CalculateAsync(int id)
    {
        var run = await DraftAsync(id);
        var rules = await _setup.GetRulesAsync();
        var start = run.PeriodMonth;
        var days = DateTime.DaysInMonth(start.Year, start.Month);
        var end = start.AddDays(days - 1);

        var names = (await _salaries.GetComponentsAsync(Tenant))
            .ToDictionary(c => c.Code, c => c.Name ?? c.Code, StringComparer.OrdinalIgnoreCase);
        var elements = (await _salaries.GetElementsAsync(Tenant)).ToLookup(e => e.EmployeeId, StringComparer.OrdinalIgnoreCase);
        var profiles = (await _salaries.GetProfilesAsync(Tenant))
            .ToDictionary(p => p.EmployeeId, StringComparer.OrdinalIgnoreCase);
        var extras = (await _runs.GetAdjustmentsAsync(id)).ToLookup(a => a.EmployeeId, StringComparer.OrdinalIgnoreCase);
        var loans = (await _loans.GetDueAsync(Tenant, start)).ToLookup(d => d.EmployeeId, StringComparer.OrdinalIgnoreCase);
        var rows = new List<PayrollRunEmployeeRow>();

        foreach (var employee in await _salaries.GetEmployeesAsync(Tenant))
        {
            var (earnings, deductions, _) = SalaryService.Sort(elements[employee.EmployeeId]);
            if (earnings.Count == 0 || employee.HireDate?.Date > end)
                continue;

            // Someone who joins during the month is paid for the calendar days from the hire date.
            var daysPaid = employee.HireDate?.Date > start ? (end - employee.HireDate.Value.Date).Days + 1 : days;
            if (daysPaid < days)
                earnings = earnings.Select(l => l with
                {
                    Amount = Math.Round(l.Amount * daysPaid / days, 2, MidpointRounding.AwayFromZero)
                }).ToList();

            var extra = extras[employee.EmployeeId].ToList();
            var bonuses = extra.Where(a => a.Kind == "P").Select(a => new PayLine(a.Code, a.Amount)).ToList();
            var penalties = extra.Where(a => a.Kind == "D").Select(a => new PayLine(a.Code, a.Amount)).ToList();
            var profile = SalaryService.ToProfile(profiles.GetValueOrDefault(employee.EmployeeId));
            var repayments = loans[employee.EmployeeId].ToList();
            var result = PayrollCalculator.Calculate(
                rules, earnings,
                deductions.Concat(penalties).Concat(repayments.Select(r => new PayLine(LoanCode, r.Amount))).ToList(),
                profile, bonuses);

            PayslipLine Line(PayLine l, bool oneOff) => new(l.Code, names.GetValueOrDefault(l.Code, l.Code), l.Amount, oneOff);
            var payslip = new Payslip(
                earnings.Select(l => Line(l, false)).Concat(bonuses.Select(l => Line(l, true))).ToList(),
                deductions.Select(l => Line(l, false)).Concat(penalties.Select(l => Line(l, true)))
                    .Concat(repayments.Select(r => new PayslipLine(
                        LoanCode, $"Loan Repayment ({r.LoanType})", r.Amount, false, r.ScheduleId)))
                    .ToList(),
                result, daysPaid, days);

            rows.Add(new PayrollRunEmployeeRow
            {
                EmployeeId = employee.EmployeeId,
                EmployeeName = employee.Name,
                Department = employee.Department,
                GrossPay = result.GrossPay,
                Paye = result.Paye,
                Deductions = result.TotalDeductions,
                NetPay = result.NetPay,
                EmployerCost = result.EmployerCost,
                PayslipJson = JsonSerializer.Serialize(payslip, Json)
            });
        }

        if (!await _runs.SaveCalculationAsync(Tenant, id, rows, _current.Username))
            throw new ArgumentException("This run is no longer a draft.");
    }

    public async Task AddAdjustmentAsync(int id, AdjustmentInput input)
    {
        await DraftAsync(id);

        var component = (await _salaries.GetComponentsAsync(Tenant))
            .FirstOrDefault(c => Same(c.Code, input.Code) && !SalaryService.IsStatutory(c.Code))
            ?? throw new ArgumentException("Choose a pay component.");
        if (input.Amount is <= 0 or > 1_000_000_000_000m)
            throw new ArgumentException("Enter an amount above zero.");
        if (!(await _runs.GetEmployeesAsync(id)).Any(e => Same(e.EmployeeId, input.EmployeeId)))
            throw new ArgumentException("That employee is not in this run.");

        var note = input.Note?.Trim();
        await _runs.AddAdjustmentAsync(id, new PayrollAdjustmentRow
        {
            EmployeeId = input.EmployeeId,
            Code = component.Code,
            Kind = component.Kind,
            Amount = Math.Round(input.Amount, 2),
            Note = note is { Length: > 200 } ? note[..200] : note,
            AddedBy = _current.Username
        });

        await CalculateAsync(id);
        await AuditAsync(id, "AddPayrollAdjustment");
    }

    public async Task RemoveAdjustmentAsync(int id, int adjustmentId)
    {
        await DraftAsync(id);
        if (!await _runs.DeleteAdjustmentAsync(id, adjustmentId))
            throw new ArgumentException("That item is no longer there.");

        await CalculateAsync(id);
        await AuditAsync(id, "RemovePayrollAdjustment");
    }

    public async Task DeleteAsync(int id)
    {
        await FindAsync(id);
        if (!await _runs.DeleteDraftAsync(Tenant, id))
            throw new ArgumentException("Only a draft can be deleted.");

        await AuditAsync(id, "DeletePayrollRun");
    }

    public async Task SubmitAsync(int id)
    {
        await DraftAsync(id);

        var employees = await _runs.GetEmployeesAsync(id);
        if (employees.Count == 0)
            throw new ArgumentException("There is nobody to pay. Set up salaries first.");

        var negative = employees.Where(e => e.NetPay < 0).Select(e => e.EmployeeName).ToList();
        if (negative.Count > 0)
            throw new ArgumentException($"Deductions are more than the pay for: {string.Join(", ", negative)}.");

        await EnsureLoansCurrentAsync(await FindAsync(id), employees);

        await _workflows.ReplaceRequestStepsAsync(
            Tenant, Request, id.ToString(), await _workflows.GetStepsAsync(Tenant, Request));
        if (!await _runs.SubmitAsync(Tenant, id, _current.Username))
            throw new ArgumentException("This run is no longer a draft.");

        await AuditAsync(id, "SubmitPayrollRun");
    }

    public async Task WithdrawAsync(int id)
    {
        var run = await FindAsync(id);
        if (!Same(run.SubmittedBy, _current.Username) && !(await GrantedAsync()).Contains(Permissions.All))
            throw new ArgumentException("Only the person who submitted this run can withdraw it.");
        if (!await _runs.ReturnToDraftAsync(Tenant, id, null))
            throw new ArgumentException("This run is not waiting for approval.");

        await _workflows.SkipPendingAsync(Tenant, Request, id.ToString());
        await AuditAsync(id, "WithdrawPayrollRun");
    }

    public async Task<string> DecideAsync(int id, bool approve, string? comment)
    {
        var run = await FindAsync(id);
        if (run.Status != "Submitted")
            throw new ArgumentException("This run is not waiting for approval.");

        var route = await RouteAsync(run);
        if (!route.CanDecide)
            throw new ArgumentException("You cannot approve or reject this run.");

        comment = comment?.Trim() is { Length: > 500 } tooLong ? tooLong[..500] : comment?.Trim();

        if (route.Current is not null && !await _workflows.DecideStepAsync(
                route.Current.Id, approve ? "Approved" : "Rejected", _current.Username, comment))
            throw new ArgumentException("Someone else has just decided this step.");

        if (!approve)
        {
            if (!await _runs.ReturnToDraftAsync(Tenant, id, $"Rejected by {_current.Username}: {comment}"))
                throw new ArgumentException("This run is not waiting for approval.");

            await _workflows.SkipPendingAsync(Tenant, Request, id.ToString());
            await AuditAsync(id, "RejectPayrollRun");
            return "Rejected. The run is back in draft.";
        }

        if (route.Next is not null)
            return "Approved. It now goes to the next approver.";

        try
        {
            var rules = await _setup.GetRulesAsync();
            var employees = await _runs.GetEmployeesAsync(id);
            var lines = employees
                .SelectMany(e => Post(e.EmployeeId, JsonSerializer.Deserialize<Payslip>(e.PayslipJson, Json)!, rules))
                .ToList();

            if (!await _runs.ApproveAsync(Tenant, id, _current.Username, comment, lines, rules.Currency, LoanLines(employees)))
                throw new ArgumentException("This run is not waiting for approval.");
        }
        catch (Exception ex)
        {
            if (route.Current is not null)
                await _workflows.ReopenStepAsync(route.Current.Id);
            if (ex is InvalidOperationException)
                throw new ArgumentException(ex.Message);
            throw;
        }

        await AuditAsync(id, "ApprovePayrollRun");
        return "Approved. The payroll is now locked.";
    }

    public Task<IReadOnlyList<WorkflowStep>> GetApprovalStepsAsync() => _workflows.GetStepsAsync(Tenant, Request);

    public async Task SaveApprovalStepsAsync(IReadOnlyList<WorkflowStep> steps)
    {
        await ApprovalRouting.ValidateAsync(_workflows, Tenant, steps);
        await _workflows.SaveStepsAsync(Tenant, Request, steps);
        await _auditLog.LogPermissionChangeAsync(
            _http.HttpContext!.User, _current.CompanyId, "workflow:payroll", "UpdateWorkflow");
    }

    private static List<LoanDeduction> LoanLines(IEnumerable<PayrollRunEmployeeRow> employees) =>
        employees.SelectMany(e => JsonSerializer.Deserialize<Payslip>(e.PayslipJson, Json)!.Deductions)
            .Where(l => l.ScheduleId is not null)
            .Select(l => new LoanDeduction(l.ScheduleId!.Value, l.Amount))
            .ToList();

    /// <summary>A loan approved, paused or settled after the calculation would otherwise be missed or taken twice.</summary>
    private async Task EnsureLoansCurrentAsync(PayrollRunRow run, IReadOnlyList<PayrollRunEmployeeRow> employees)
    {
        var paid = employees.Select(e => e.EmployeeId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var due = (await _loans.GetDueAsync(Tenant, run.PeriodMonth))
            .Where(d => paid.Contains(d.EmployeeId))
            .Select(d => new LoanDeduction(d.ScheduleId, d.Amount));

        if (!due.ToHashSet().SetEquals(LoanLines(employees)))
            throw new ArgumentException("Loans have changed since this run was calculated. Press Recalculate first.");
    }

    /// <summary>One history line per employee and pay type, as the existing table is keyed.</summary>
    private static IEnumerable<PostedLine> Post(string employeeId, Payslip payslip, PayrollRules rules)
    {
        var result = payslip.Result;
        var earnings = payslip.Earnings.Select(l =>
            new PostedLine(employeeId, l.Code, "P", l.Name, l.Amount, rules.Component(l.Code).Taxable));
        var deductions = payslip.Deductions.Select(l => new PostedLine(employeeId, l.Code, "D", l.Name, l.Amount, false))
            .Concat(new (string Code, string Name, decimal Amount)[]
            {
                ("TAX", "PAYE TAX", result.Paye),
                ("PENSION", "PENSION", result.Pension + result.VoluntaryPension),
                ("NHF", "NATIONAL HOUSING FUND", result.Nhf),
                ("NHIS", "HEALTH INSURANCE", result.Nhis)
            }.Select(s => new PostedLine(employeeId, s.Code, "D", s.Name, s.Amount, false)));

        return earnings.Concat(deductions)
            .GroupBy(l => l.Code, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First() with { Amount = g.Sum(l => l.Amount) })
            .Where(l => l.Amount != 0);
    }

    private async Task<ApprovalRouting.Route> RouteAsync(PayrollRunRow run) => await ApprovalRouting.ResolveAsync(
        _workflows, Tenant, Request, run.Id.ToString(), _current.Username, await GrantedAsync(), await InvolvedAsync(run));

    /// <summary>Whoever worked on the run, and anyone it pays a one-off amount to, cannot approve it.</summary>
    private async Task<IReadOnlyCollection<string?>> InvolvedAsync(PayrollRunRow run) =>
        (run.Preparers?.Split('|', StringSplitOptions.RemoveEmptyEntries) ?? [])
            .Concat((await _runs.GetAdjustmentsAsync(run.Id)).Where(a => a.Kind == "P").Select(a => a.EmployeeId))
            .Append(run.SubmittedBy)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private async Task<PayrollRunRow> FindAsync(int id) =>
        (await _runs.GetRunsAsync(Tenant, id)).FirstOrDefault()
        ?? throw new ArgumentException("That payroll run does not exist.");

    private async Task<PayrollRunRow> DraftAsync(int id)
    {
        var run = await FindAsync(id);
        return run.Status == "Draft" ? run : throw new ArgumentException("Only a draft can be changed.");
    }

    private Task<IReadOnlySet<string>> GrantedAsync() => _permissions.GetUserPermissionsAsync(_http.HttpContext!.User);

    private static bool Has(IReadOnlySet<string> granted, string permission) =>
        granted.Contains(Permissions.All) || granted.Contains(permission);

    private Task AuditAsync(int id, string operation) =>
        _auditLog.LogPermissionChangeAsync(_http.HttpContext!.User, _current.CompanyId, $"payroll:run:{id}", operation);

    private static bool Same(string? a, string? b) => a is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
