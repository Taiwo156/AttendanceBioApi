using System.Text.Json;
using System.Text.RegularExpressions;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Payroll;
using AttendanceBioAPI.Service.Security;
using Microsoft.AspNetCore.Http;

namespace AttendanceBioAPI.Service;

public partial class SalaryService : ISalaryService
{
    private const decimal MaxAmount = 1_000_000_000_000m;

    /// <summary>These are worked out from the rules, so they are never typed in as deductions.</summary>
    private static readonly HashSet<string> Statutory =
        new(StringComparer.OrdinalIgnoreCase) { "TAX", "PAYE", "PENSION", "NHF", "NHIS" };

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ISalaryRepository _repository;
    private readonly IPaymentDetailsRepository _payments;
    private readonly IWorkflowRepository _workflows;
    private readonly ICurrentUserService _current;
    private readonly IPermissionService _permissions;
    private readonly IAuditLogService _auditLog;
    private readonly IHttpContextAccessor _http;

    public SalaryService(
        ISalaryRepository repository,
        IPaymentDetailsRepository payments,
        IWorkflowRepository workflows,
        ICurrentUserService current,
        IPermissionService permissions,
        IAuditLogService auditLog,
        IHttpContextAccessor http)
    {
        _repository = repository;
        _payments = payments;
        _workflows = workflows;
        _current = current;
        _permissions = permissions;
        _auditLog = auditLog;
        _http = http;
    }

    private Tenant Tenant => new(_current.CompanyId, _current.DivisionId, _current.DepartmentId);

    public async Task<PayrollRules> GetRulesAsync()
    {
        var json = await _repository.GetRulesJsonAsync(Tenant);
        return (json is null ? null : JsonSerializer.Deserialize<PayrollRules>(json, Json)) ?? PayrollRules.Nigeria2026();
    }

    public async Task SaveRulesAsync(PayrollRules rules)
    {
        rules.Validate();
        await _repository.SaveRulesJsonAsync(Tenant, JsonSerializer.Serialize(rules, Json), _current.Username);
        await AuditAsync("payroll:rules", "UpdatePayrollRules");
    }

    public async Task<IReadOnlyList<ComponentInfo>> GetComponentsAsync()
    {
        var rules = await GetRulesAsync();

        return (await _repository.GetComponentsAsync(Tenant))
            .Where(c => !Statutory.Contains(c.Code))
            .Select(c =>
            {
                var rule = rules.Component(c.Code);
                var earning = c.Kind == "P";
                return new ComponentInfo(
                    c.Code, string.IsNullOrWhiteSpace(c.Name) ? c.Code : c.Name, c.Kind,
                    earning && rule.Taxable, earning && rule.Pensionable, earning && rule.NhfBase);
            })
            .ToList();
    }

    public async Task AddComponentAsync(NewComponent component)
    {
        var code = (component.Code ?? string.Empty).Trim().ToUpperInvariant();
        var name = (component.Name ?? string.Empty).Trim();

        if (!CodePattern().IsMatch(code))
            throw new ArgumentException("Use 2 to 36 letters, numbers, spaces, hyphens or underscores for the code.");
        if (name.Length is 0 or > 72)
            throw new ArgumentException("Enter a name of up to 72 characters.");
        if (component.Kind is not ("P" or "D"))
            throw new ArgumentException("Choose earning or deduction.");
        if (Statutory.Contains(code))
            throw new ArgumentException($"{code} is calculated automatically from the statutory rules.");

        if (!await _repository.AddComponentAsync(Tenant, new PayComponent { Code = code, Name = name, Kind = component.Kind }))
            throw new ArgumentException($"A component with the code {code} already exists.");

        await AuditAsync($"payroll:component:{code}", "AddPayComponent");
    }

    public async Task<IReadOnlyList<SalaryListItem>> GetSalariesAsync()
    {
        var rules = await GetRulesAsync();
        var employees = await _repository.GetEmployeesAsync(Tenant);
        var elements = (await _repository.GetElementsAsync(Tenant))
            .ToLookup(e => e.EmployeeId, StringComparer.OrdinalIgnoreCase);
        var profiles = (await _repository.GetProfilesAsync(Tenant))
            .ToDictionary(p => p.EmployeeId, StringComparer.OrdinalIgnoreCase);
        var waiting = (await _repository.GetPendingChangesAsync(Tenant))
            .Select(c => c.EmployeeId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rejected = (await _repository.GetLatestRejectionsAsync(Tenant))
            .ToDictionary(r => r.EmployeeId, StringComparer.OrdinalIgnoreCase);

        return employees.Select(employee =>
        {
            var (earnings, deductions, _) = Sort(elements[employee.EmployeeId]);
            var result = PayrollCalculator.Calculate(
                rules, earnings, deductions, ToProfile(profiles.GetValueOrDefault(employee.EmployeeId)));

            return new SalaryListItem(
                employee.EmployeeId, employee.Name, employee.Department, earnings.Count > 0,
                result.GrossPay, result.Paye, result.NetPay, result.EmployerCost,
                waiting.Contains(employee.EmployeeId),
                rejected.GetValueOrDefault(employee.EmployeeId) is { } r
                    ? $"Rejected by {r.DecidedBy}" + (string.IsNullOrWhiteSpace(r.DecisionComment) ? "" : $": {r.DecisionComment}")
                    : null);
        }).ToList();
    }

    public async Task<SalaryDetail?> GetSalaryAsync(string employeeId)
    {
        var employee = await FindEmployeeAsync(employeeId);
        if (employee is null)
            return null;

        var (earnings, deductions, ignored) = Sort(await _repository.GetElementsAsync(Tenant, employee.EmployeeId));
        var profile = ToProfile((await _repository.GetProfilesAsync(Tenant, employee.EmployeeId)).FirstOrDefault());
        var rules = await GetRulesAsync();
        var result = PayrollCalculator.Calculate(rules, earnings, deductions, profile);
        var waiting = (await _repository.GetPendingChangesAsync(Tenant, employee.EmployeeId)).FirstOrDefault();
        var pending = waiting is null ? null : await DescribeAsync(waiting);

        return new SalaryDetail(
            employee.EmployeeId, employee.Name, employee.Department, employee.HireDate,
            pending is null && await CanEditAsync(employee.EmployeeId), earnings, deductions, ignored, profile, result,
            await _repository.GetHistoryAsync(Tenant, employee.EmployeeId), pending);
    }

    public async Task<PayResult> PreviewAsync(SalaryInput input)
    {
        Check(input.Earnings, input.Deductions, input.Profile);
        return PayrollCalculator.Calculate(await GetRulesAsync(), input.Earnings, input.Deductions, input.Profile);
    }

    public async Task<SolvedSalary> SolveForNetAsync(NetTargetInput input)
    {
        Check(input.Split, input.Deductions, input.Profile);

        if (input.TargetNet is <= 0 or > MaxAmount)
            throw new ArgumentException("Enter the take-home pay you want.");
        if (input.Split.Sum(s => s.Amount) != 100m)
            throw new ArgumentException("The percentages must add up to 100.");

        var (earnings, result) = PayrollCalculator.SolveForNet(
            await GetRulesAsync(), input.TargetNet, input.Split, input.Deductions, input.Profile);

        return new SolvedSalary(earnings, result);
    }

    public async Task<SaveOutcome> SaveSalaryAsync(string employeeId, SalaryInput input)
    {
        var employee = await FindEmployeeAsync(employeeId);
        if (employee is null)
            return SaveOutcome.NotFound;

        if ((await _repository.GetPendingChangesAsync(Tenant, employee.EmployeeId)).Count > 0)
            throw new ArgumentException("A change for this employee is already waiting for approval.");

        if (!await CanEditAsync(employee.EmployeeId))
            throw new ArgumentException("You cannot change your own salary. Ask another administrator.");

        Check(input.Earnings, input.Deductions, input.Profile);

        var rent = (await _repository.GetProfilesAsync(Tenant, employee.EmployeeId)).FirstOrDefault()?.AnnualRent ?? 0;
        foreach (var waiting in await _payments.GetPendingAsync(Tenant, employee.EmployeeId))
        {
            var from = JsonSerializer.Deserialize<GuardedDetails>(waiting.CurrentJson)!.AnnualRent;
            var to = JsonSerializer.Deserialize<GuardedDetails>(waiting.ProposedJson)!.AnnualRent;
            if (from != to || input.Profile.AnnualRent != rent)
                throw new ArgumentException("A rent change is waiting for approval. Submit this after it is decided.");
        }

        var earnings = input.Earnings.Where(l => l.Amount > 0).ToList();
        var deductions = input.Deductions.Where(l => l.Amount > 0).ToList();
        var components = await _repository.GetComponentsAsync(Tenant);
        var elements = ToElements(earnings, deductions, components);

        var rules = await GetRulesAsync();
        var result = PayrollCalculator.Calculate(rules, earnings, deductions, input.Profile);
        if (result.NetPay < 0)
            throw new ArgumentException("Deductions are more than the pay.");

        var note = input.Note?.Trim();
        var entry = new SalaryHistoryEntry
        {
            ChangedBy = _current.Username,
            GrossPay = result.GrossPay,
            NetPay = result.NetPay,
            Note = note is { Length: > 500 } ? note[..500] : note
        };
        var snapshot = JsonSerializer.Serialize(new Snapshot(earnings, deductions, input.Profile), Json);

        var id = await _repository.SubmitChangeAsync(Tenant, employee.EmployeeId, entry, snapshot)
            ?? throw new ArgumentException("A change for this employee is already waiting for approval.");

        await _workflows.ReplaceRequestStepsAsync(
            Tenant, Salary, id.ToString(), await _workflows.GetStepsAsync(Tenant, Salary));
        await AuditAsync(employee.EmployeeId, "SubmitSalaryChange");
        return SaveOutcome.Submitted;
    }

    private static List<SalaryElement> ToElements(
        IReadOnlyList<PayLine> earnings, IReadOnlyList<PayLine> deductions, IReadOnlyList<PayComponent> components)
    {
        var elements = new List<SalaryElement>();

        foreach (var (line, kind) in earnings.Select(l => (l, "P")).Concat(deductions.Select(l => (l, "D"))))
        {
            var component = components.FirstOrDefault(c => Same(c.Code, line.Code));
            if (component is null || component.Kind != kind || Statutory.Contains(line.Code))
                throw new ArgumentException($"{line.Code} is not one of your {(kind == "P" ? "earnings" : "deductions")}.");

            elements.Add(new SalaryElement { Code = component.Code, Kind = kind, Amount = Math.Round(line.Amount, 2) });
        }

        return elements;
    }

    private Task<bool> ApplyAsync(
        string employeeId, IReadOnlyList<SalaryElement> elements, IReadOnlyList<PayComponent> components,
        PayrollRules rules, TaxProfile profile, SalaryHistoryEntry entry, int pendingId) =>
        _repository.SaveSalaryAsync(
            Tenant, employeeId, elements, components,
            elements.Where(e => e.Kind == "P" && rules.Component(e.Code).Taxable)
                .Select(e => e.Code).ToHashSet(StringComparer.OrdinalIgnoreCase),
            Statutory, rules.Currency,
            new SalaryProfileRow
            {
                EmployeeId = employeeId,
                AnnualRent = profile.AnnualRent,
                PensionEnabled = profile.PensionEnabled,
                NhfEnabled = profile.NhfEnabled,
                VoluntaryPension = profile.VoluntaryPension,
                Nhis = profile.Nhis,
                LifeAssurance = profile.LifeAssurance,
                MortgageInterest = profile.MortgageInterest
            },
            entry, pendingId);

    public async Task<IReadOnlyList<SalaryStructure>> GetStructuresAsync() =>
        (await _repository.GetStructuresAsync(Tenant))
            .GroupBy(r => r.StructureId)
            .Select(group => new SalaryStructure(
                group.Key,
                string.IsNullOrWhiteSpace(group.First().Name) ? group.Key : group.First().Name!,
                // Grades made with fixed amounts elsewhere can be used here but not rewritten.
                group.All(r => r.Basis == "PERCENT"),
                group.Select(r => r.Basis == "PERCENT"
                    ? new StructureLine(r.Code, r.Percent, null)
                    : new StructureLine(r.Code, null, r.Amount ?? 0)).ToList()))
            .ToList();

    public async Task SaveStructureAsync(string? id, StructureInput input)
    {
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length is 0 or > 100)
            throw new ArgumentException("Give the structure a name of up to 100 characters.");

        var lines = input.Lines ?? [];
        var earnings = (await _repository.GetComponentsAsync(Tenant)).Where(c => c.Kind == "P").ToList();

        if (lines.Count == 0 || lines.Any(l => l.Percent is null or <= 0 || !earnings.Any(e => Same(e.Code, l.Code))))
            throw new ArgumentException("Each line needs an earning and a percentage above zero.");
        if (lines.Select(l => l.Code.ToUpperInvariant()).Distinct().Count() != lines.Count)
            throw new ArgumentException("An earning appears twice.");
        if (lines.Sum(l => l.Percent) != 100m)
            throw new ArgumentException("The percentages must add up to 100.");

        var existing = await GetStructuresAsync();
        if (id is not null && !existing.Any(s => Same(s.Id, id) && s.Editable))
            throw new ArgumentException("This structure cannot be changed here.");
        if (existing.Any(s => !Same(s.Id, id) && Same(s.Name, name)))
            throw new ArgumentException("Another structure already has that name.");

        var rules = await GetRulesAsync();

        await _repository.SaveStructureAsync(
            Tenant, id ?? $"PS-{Guid.NewGuid():N}"[..15], name,
            lines.Select(l => new SalaryStructureRow { Code = l.Code, Percent = l.Percent }).ToList(),
            lines.Where(l => rules.Component(l.Code).Taxable).Select(l => l.Code)
                .ToHashSet(StringComparer.OrdinalIgnoreCase));

        await AuditAsync($"payroll:structure:{name}", "SaveSalaryStructure");
    }

    public async Task DeleteStructureAsync(string id)
    {
        if (!(await GetStructuresAsync()).Any(s => Same(s.Id, id) && s.Editable))
            throw new ArgumentException("This structure cannot be deleted here.");

        await _repository.DeleteStructureAsync(Tenant, id);
        await AuditAsync($"payroll:structure:{id}", "DeleteSalaryStructure");
    }

    private async Task<SalaryEmployee?> FindEmployeeAsync(string employeeId) =>
        string.IsNullOrWhiteSpace(employeeId)
            ? null
            : (await _repository.GetEmployeesAsync(Tenant, employeeId)).FirstOrDefault();

    private async Task<bool> CanEditAsync(string employeeId)
    {
        var granted = await _permissions.GetUserPermissionsAsync(_http.HttpContext!.User);

        return granted.Contains(Permissions.All) ||
            (granted.Contains(Permissions.PayrollManage) &&
             !(await _workflows.GetSameAsAsync(Tenant, _current.Username)).Contains(employeeId));
    }

    private Task AuditAsync(string target, string operation) =>
        _auditLog.LogPermissionChangeAsync(_http.HttpContext!.User, _current.CompanyId, target, operation);

    internal static bool IsStatutory(string code) => Statutory.Contains(code);

    internal static (List<PayLine> Earnings, List<PayLine> Deductions, List<PayLine> Ignored) Sort(
        IEnumerable<SalaryElement> elements)
    {
        var all = elements.ToList();

        return (
            all.Where(e => e.Kind == "P").Select(e => new PayLine(e.Code, e.Amount)).ToList(),
            all.Where(e => e.Kind == "D" && !Statutory.Contains(e.Code)).Select(e => new PayLine(e.Code, e.Amount)).ToList(),
            all.Where(e => e.Kind == "D" && Statutory.Contains(e.Code)).Select(e => new PayLine(e.Code, e.Amount)).ToList());
    }

    internal static TaxProfile ToProfile(SalaryProfileRow? row) => row is null
        ? new TaxProfile()
        : new TaxProfile
        {
            AnnualRent = row.AnnualRent,
            PensionEnabled = row.PensionEnabled,
            NhfEnabled = row.NhfEnabled,
            VoluntaryPension = row.VoluntaryPension,
            Nhis = row.Nhis,
            LifeAssurance = row.LifeAssurance,
            MortgageInterest = row.MortgageInterest
        };

    private static void Check(IReadOnlyList<PayLine>? earnings, IReadOnlyList<PayLine>? deductions, TaxProfile? profile)
    {
        if (earnings is null || deductions is null || profile is null || earnings.Count + deductions.Count > 100)
            throw new ArgumentException("The salary details are not complete.");

        foreach (var lines in new[] { earnings, deductions })
        {
            if (lines.Any(l => string.IsNullOrWhiteSpace(l.Code) || l.Amount is < 0 or > MaxAmount))
                throw new ArgumentException("Each line needs a component and an amount of zero or more.");
            if (lines.Select(l => l.Code.ToUpperInvariant()).Distinct().Count() != lines.Count)
                throw new ArgumentException("A component appears twice.");
        }

        var amounts = new[]
        {
            profile.AnnualRent, profile.VoluntaryPension, profile.Nhis, profile.LifeAssurance, profile.MortgageInterest
        };
        if (amounts.Any(a => a is < 0 or > MaxAmount))
            throw new ArgumentException("Tax details cannot be negative.");
    }

    private static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex("^[A-Z0-9][A-Z0-9 _-]{1,35}$")]
    private static partial Regex CodePattern();
}
