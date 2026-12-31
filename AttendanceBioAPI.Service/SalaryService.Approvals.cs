using System.Globalization;
using System.Text.Json;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Payroll;
using AttendanceBioAPI.Service.Security;

namespace AttendanceBioAPI.Service;

/// <summary>
/// Maker and checker: whoever enters a salary change, and the employee it is about, can never approve it.
/// The final approval needs the "Approve payroll" permission.
/// </summary>
public partial class SalaryService
{
    private const string Salary = "Salary";

    private sealed record Snapshot(IReadOnlyList<PayLine> Earnings, IReadOnlyList<PayLine> Deductions, TaxProfile Profile);

    public async Task<IReadOnlyList<SalaryChange>> GetPendingChangesAsync()
    {
        var changes = new List<SalaryChange>();

        foreach (var row in await _repository.GetPendingChangesAsync(Tenant))
        {
            var change = await DescribeAsync(row);
            // Only what this user can decide: never their own submission or their own pay.
            if (change.CanDecide)
                changes.Add(change);
        }

        return changes;
    }

    public async Task<string> DecideChangeAsync(int id, bool approve, string? comment)
    {
        var row = await FindPendingAsync(id);
        var (_, canDecide, current, next) = await WhoDecidesAsync(row);
        if (!canDecide)
            throw new ArgumentException("You cannot decide this change.");

        comment = comment?.Trim() is { Length: > 500 } tooLong ? tooLong[..500] : comment?.Trim();

        if (current is not null && !await _workflows.DecideStepAsync(
                current.Id, approve ? "Approved" : "Rejected", _current.Username, comment))
            throw new ArgumentException("Someone else has just decided this step.");

        if (!approve)
        {
            if (!await _repository.CloseChangeAsync(Tenant, id, "Rejected", _current.Username, comment))
                throw new ArgumentException("This change is no longer waiting.");

            await _workflows.SkipPendingAsync(Tenant, Salary, id.ToString());
            await AuditAsync(row.EmployeeId, "RejectSalaryChange");
            return "Rejected. The salary stays as it was.";
        }

        if (next is not null)
            return "Approved. It now goes to the next approver.";

        try
        {
            var snapshot = Read(row);
            var components = await _repository.GetComponentsAsync(Tenant);

            if (!await ApplyAsync(
                    row.EmployeeId, ToElements(snapshot.Earnings, snapshot.Deductions, components), components,
                    await GetRulesAsync(), snapshot.Profile,
                    new SalaryHistoryEntry
                    {
                        ChangedBy = row.ChangedBy,
                        GrossPay = row.GrossPay,
                        NetPay = row.NetPay,
                        DecidedBy = _current.Username,
                        DecisionComment = comment
                    },
                    id))
                throw new ArgumentException("This change is no longer waiting.");
        }
        catch when (current is not null)
        {
            // Nothing was applied, so the step is open again.
            await _workflows.ReopenStepAsync(current.Id);
            throw;
        }

        await AuditAsync(row.EmployeeId, "ApproveSalaryChange");
        return "Approved. The new salary is now in effect.";
    }

    public async Task CancelChangeAsync(int id)
    {
        var row = await FindPendingAsync(id);
        if (!await CanCancelAsync(row))
            throw new ArgumentException("Only the person who submitted this change can withdraw it.");

        if (!await _repository.CloseChangeAsync(Tenant, id, "Cancelled", _current.Username, null))
            throw new ArgumentException("This change is no longer waiting.");

        await _workflows.SkipPendingAsync(Tenant, Salary, id.ToString());
        await AuditAsync(row.EmployeeId, "CancelSalaryChange");
    }

    public Task<IReadOnlyList<WorkflowStep>> GetApprovalStepsAsync() => _workflows.GetStepsAsync(Tenant, Salary);

    public async Task SaveApprovalStepsAsync(IReadOnlyList<WorkflowStep> steps)
    {
        await ApprovalRouting.ValidateAsync(_workflows, Tenant, steps);
        await _workflows.SaveStepsAsync(Tenant, Salary, steps);
        await AuditAsync("workflow:salary", "UpdateWorkflow");
    }

    private async Task<SalaryChangeRow> FindPendingAsync(int id) =>
        (await _repository.GetPendingChangesAsync(Tenant, id: id)).FirstOrDefault()
        ?? throw new ArgumentException("This change is no longer waiting.");

    private static Snapshot Read(SalaryChangeRow row) => JsonSerializer.Deserialize<Snapshot>(row.SnapshotJson, Json)!;

    private async Task<bool> CanCancelAsync(SalaryChangeRow row) =>
        Same(row.ChangedBy, _current.Username) ||
        (await _permissions.GetUserPermissionsAsync(_http.HttpContext!.User)).Contains(Permissions.All);

    private async Task<ApprovalRouting.Route> WhoDecidesAsync(SalaryChangeRow row) => await ApprovalRouting.ResolveAsync(
        _workflows, Tenant, Salary, row.Id.ToString(), _current.Username,
        await _permissions.GetUserPermissionsAsync(_http.HttpContext!.User), new[] { row.ChangedBy, row.EmployeeId });

    private async Task<SalaryChange> DescribeAsync(SalaryChangeRow row)
    {
        var rules = await GetRulesAsync();
        var employee = await FindEmployeeAsync(row.EmployeeId);
        var (earnings, deductions, _) = Sort(await _repository.GetElementsAsync(Tenant, row.EmployeeId));
        var profile = ToProfile((await _repository.GetProfilesAsync(Tenant, row.EmployeeId)).FirstOrDefault());
        var now = PayrollCalculator.Calculate(rules, earnings, deductions, profile);
        var proposed = Read(row);
        var (waitingFor, canDecide, _, _) = await WhoDecidesAsync(row);
        var names = (await _repository.GetComponentsAsync(Tenant))
            .ToDictionary(c => c.Code, c => c.Name ?? c.Code, StringComparer.OrdinalIgnoreCase);

        var lines = new List<ChangeLine>();
        void Add(string item, string from, string to)
        {
            if (from != to) lines.Add(new ChangeLine(item, from, to));
        }
        static string Number(decimal value) => value.ToString("N2", CultureInfo.InvariantCulture);
        static string YesNo(bool value) => value ? "Yes" : "No";

        foreach (var (before, after) in new[] { (earnings, proposed.Earnings), (deductions, proposed.Deductions) })
        {
            foreach (var code in before.Concat(after).Select(l => l.Code).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                Add(names.GetValueOrDefault(code, code),
                    Number(before.FirstOrDefault(l => Same(l.Code, code))?.Amount ?? 0),
                    Number(after.FirstOrDefault(l => Same(l.Code, code))?.Amount ?? 0));
            }
        }

        var next = proposed.Profile;
        Add("Contributes to pension", YesNo(profile.PensionEnabled), YesNo(next.PensionEnabled));
        Add("Contributes to housing fund", YesNo(profile.NhfEnabled), YesNo(next.NhfEnabled));
        Add("Rent paid per year", Number(profile.AnnualRent), Number(next.AnnualRent));
        Add("Voluntary pension", Number(profile.VoluntaryPension), Number(next.VoluntaryPension));
        Add("Health insurance", Number(profile.Nhis), Number(next.Nhis));
        Add("Life assurance", Number(profile.LifeAssurance), Number(next.LifeAssurance));
        Add("Home loan interest", Number(profile.MortgageInterest), Number(next.MortgageInterest));

        return new SalaryChange(
            row.Id, row.EmployeeId, employee?.Name ?? row.EmployeeId, row.ChangedBy, row.ChangedAt, row.Note,
            now.GrossPay, row.GrossPay, now.NetPay, row.NetPay, lines, waitingFor, canDecide,
            await CanCancelAsync(row), rules.Currency);
    }
}
