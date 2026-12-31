using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Payroll;
using AttendanceBioAPI.Service.Security;
using Microsoft.AspNetCore.Http;

namespace AttendanceBioAPI.Service;

/// <summary>
/// An employee's bank and statutory details. Anything that redirects pay or changes tax needs a second
/// person: the same approvers as salary changes, never the submitter or the employee concerned.
/// </summary>
public class PaymentDetailsService : IPaymentDetailsService
{
    private const string Request = "Payment";
    private const string SalaryWorkflow = "Salary";

    private readonly IPaymentDetailsRepository _repository;
    private readonly ISalaryRepository _salaries;
    private readonly IWorkflowRepository _workflows;
    private readonly ICurrentUserService _current;
    private readonly IPermissionService _permissions;
    private readonly IAuditLogService _auditLog;
    private readonly IHttpContextAccessor _http;

    public PaymentDetailsService(
        IPaymentDetailsRepository repository, ISalaryRepository salaries, IWorkflowRepository workflows,
        ICurrentUserService current, IPermissionService permissions, IAuditLogService auditLog, IHttpContextAccessor http)
    {
        _repository = repository;
        _salaries = salaries;
        _workflows = workflows;
        _current = current;
        _permissions = permissions;
        _auditLog = auditLog;
        _http = http;
    }

    private Tenant Tenant => new(_current.CompanyId, _current.DivisionId, _current.DepartmentId);

    public async Task<PaymentDetailsView?> GetAsync(string employeeId)
    {
        var details = await FindAsync(employeeId);
        if (details is null)
            return null;

        var waiting = (await _repository.GetPendingAsync(Tenant, details.EmployeeId)).FirstOrDefault();

        return new PaymentDetailsView(
            details, await ManagesAsync(), await _repository.GetPfaNamesAsync(Tenant),
            waiting is null ? null : await DescribeAsync(waiting), TaxStates.All);
    }

    public async Task<string?> SaveAsync(string employeeId, PaymentDetailsInput input)
    {
        var details = await FindAsync(employeeId);
        if (details is null)
            return null;
        if (!await ManagesAsync())
            throw new ArgumentException("You cannot change payment details.");

        var ids = new StatutoryIds
        {
            Tin = Clean(input.Tin, 36, "TIN"),
            Pfa = Clean(input.Pfa, 36, "PFA name"),
            RsaPin = Clean(input.RsaPin, 36, "RSA PIN"),
            NhfNumber = Clean(input.NhfNumber, 36, "NHF number"),
            TaxState = TaxStates.Code(Clean(input.TaxState, 36, "PAYE tax state"))
        };
        // An older value outside the list may stay while something else is edited.
        if (ids.TaxState != details.TaxState && ids.TaxState is not null && TaxStates.All.All(t => t.Code != ids.TaxState))
            throw new ArgumentException("Choose the PAYE tax state from the list.");
        var current = Guarded(details);
        var proposed = new GuardedDetails
        {
            BankName = Clean(input.BankName, 36, "bank name"),
            AccountNumber = Clean(input.AccountNumber, 36, "account number"),
            AccountName = Clean(input.AccountName, 100, "account name"),
            AnnualRent = Math.Round(input.AnnualRent, 2)
        };

        var guarded = proposed != current;
        if (guarded)
        {
            // An old account number that is not 10 digits may stay while something else is edited.
            if (proposed.AccountNumber != current.AccountNumber && proposed.AccountNumber is { } number &&
                !Regex.IsMatch(number, "^[0-9]{10}$"))
                throw new ArgumentException("The account number must be exactly 10 digits.");
            if (proposed.AnnualRent is < 0 or > 1_000_000_000_000m)
                throw new ArgumentException("Enter the annual rent as zero or more.");
            if ((await _repository.GetPendingAsync(Tenant, details.EmployeeId)).Count > 0)
                throw new ArgumentException("A bank or rent change is already waiting for approval.");
            if (proposed.AnnualRent != current.AnnualRent &&
                (await _salaries.GetPendingChangesAsync(Tenant, details.EmployeeId)).Count > 0)
                throw new ArgumentException("A salary change is waiting for approval. Change the rent after it is decided.");
        }

        var idsChanged = ids != new StatutoryIds
        {
            Tin = details.Tin, Pfa = details.Pfa, RsaPin = details.RsaPin, NhfNumber = details.NhfNumber,
            TaxState = details.TaxState
        };
        if (!guarded && !idsChanged)
            throw new ArgumentException("Nothing has changed.");

        if (idsChanged)
        {
            await _repository.SaveIdsAsync(Tenant, details.EmployeeId, ids, _current.Username);
            await AuditAsync(details.EmployeeId, "UpdateStatutoryDetails");
        }

        if (!guarded)
            return "Saved.";

        var id = await _repository.SubmitAsync(
                Tenant, details.EmployeeId, _current.Username,
                JsonSerializer.Serialize(current), JsonSerializer.Serialize(proposed))
            ?? throw new ArgumentException("A bank or rent change is already waiting for approval.");

        await _workflows.ReplaceRequestStepsAsync(
            Tenant, Request, id.ToString(), await _workflows.GetStepsAsync(Tenant, SalaryWorkflow));
        await AuditAsync(details.EmployeeId, "SubmitPaymentChange");
        return "Sent for approval. Bank and rent details change once someone else approves.";
    }

    public async Task<IReadOnlyList<PaymentChange>> GetPendingChangesAsync()
    {
        var changes = new List<PaymentChange>();

        foreach (var row in await _repository.GetPendingAsync(Tenant))
        {
            var change = await DescribeAsync(row);
            if (change.CanDecide)
                changes.Add(change);
        }

        return changes;
    }

    public async Task<string> DecideAsync(int id, bool approve, string? comment)
    {
        var row = await FindPendingAsync(id);
        var route = await RouteAsync(row);
        if (!route.CanDecide)
            throw new ArgumentException("You cannot decide this change.");

        comment = comment?.Trim() is { Length: > 500 } tooLong ? tooLong[..500] : comment?.Trim();

        if (route.Current is not null && !await _workflows.DecideStepAsync(
                route.Current.Id, approve ? "Approved" : "Rejected", _current.Username, comment))
            throw new ArgumentException("Someone else has just decided this step.");

        if (!approve)
        {
            if (!await _repository.CloseAsync(Tenant, id, "Rejected", _current.Username, comment))
                throw new ArgumentException("This change is no longer waiting.");

            await _workflows.SkipPendingAsync(Tenant, Request, id.ToString());
            await AuditAsync(row.EmployeeId, "RejectPaymentChange");
            return "Rejected. The details stay as they were.";
        }

        if (route.Next is not null)
            return "Approved. It now goes to the next approver.";

        try
        {
            if (!await _repository.ApproveAsync(
                    Tenant, id, row.EmployeeId, Read(row.ProposedJson), row.ChangedBy, _current.Username, comment))
                throw new ArgumentException("This change is no longer waiting.");
        }
        catch when (route.Current is not null)
        {
            // Nothing was applied, so the step is open again.
            await _workflows.ReopenStepAsync(route.Current.Id);
            throw;
        }

        await AuditAsync(row.EmployeeId, "ApprovePaymentChange");
        return "Approved. The new details are now in use.";
    }

    public async Task CancelAsync(int id)
    {
        var row = await FindPendingAsync(id);
        if (!await CanCancelAsync(row))
            throw new ArgumentException("Only the person who submitted this change can withdraw it.");
        if (!await _repository.CloseAsync(Tenant, id, "Cancelled", _current.Username, null))
            throw new ArgumentException("This change is no longer waiting.");

        await _workflows.SkipPendingAsync(Tenant, Request, id.ToString());
        await AuditAsync(row.EmployeeId, "CancelPaymentChange");
    }

    private async Task<PaymentChange> DescribeAsync(PaymentChangeRow row)
    {
        var from = Read(row.CurrentJson);
        var to = Read(row.ProposedJson);
        static string Money(decimal value) => value.ToString("#,##0.00", CultureInfo.InvariantCulture);

        var lines = new (string Item, string From, string To)[]
            {
                ("Bank", from.BankName ?? "Not set", to.BankName ?? "Not set"),
                ("Account number", from.AccountNumber ?? "Not set", to.AccountNumber ?? "Not set"),
                ("Account name", from.AccountName ?? "Not set", to.AccountName ?? "Not set"),
                ("Annual rent declared", Money(from.AnnualRent), Money(to.AnnualRent))
            }
            .Where(l => l.From != l.To)
            .Select(l => new ChangeLine(l.Item, l.From, l.To))
            .ToList();

        var route = await RouteAsync(row);

        return new PaymentChange(
            row.Id, row.EmployeeId, row.EmployeeName, row.ChangedBy, row.ChangedAt, lines,
            route.WaitingFor, route.CanDecide, await CanCancelAsync(row));
    }

    private async Task<ApprovalRouting.Route> RouteAsync(PaymentChangeRow row) => await ApprovalRouting.ResolveAsync(
        _workflows, Tenant, Request, row.Id.ToString(), _current.Username,
        await GrantedAsync(), new[] { row.ChangedBy, row.EmployeeId });

    private Task<IReadOnlySet<string>> GrantedAsync() => _permissions.GetUserPermissionsAsync(_http.HttpContext!.User);

    private async Task<bool> ManagesAsync()
    {
        var granted = await GrantedAsync();
        return granted.Contains(Permissions.All) || granted.Contains(Permissions.PayrollManage);
    }

    private async Task<bool> CanCancelAsync(PaymentChangeRow row) =>
        Same(row.ChangedBy, _current.Username) || (await GrantedAsync()).Contains(Permissions.All);

    private async Task<PaymentDetailsRow?> FindAsync(string employeeId)
    {
        var row = string.IsNullOrWhiteSpace(employeeId) ? null : await _repository.GetAsync(Tenant, employeeId);
        if (row is not null)
            row.TaxState = TaxStates.Code(row.TaxState);
        return row;
    }

    private async Task<PaymentChangeRow> FindPendingAsync(int id) =>
        (await _repository.GetPendingAsync(Tenant, id: id)).FirstOrDefault()
        ?? throw new ArgumentException("This change is no longer waiting.");

    private static GuardedDetails Guarded(PaymentDetailsRow row) => new()
    {
        BankName = row.BankName,
        AccountNumber = row.AccountNumber,
        AccountName = row.AccountName,
        AnnualRent = row.AnnualRent
    };

    private static GuardedDetails Read(string json) => JsonSerializer.Deserialize<GuardedDetails>(json)!;

    private static string? Clean(string? value, int max, string what)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text) || text.Equals("DEFAULT", StringComparison.OrdinalIgnoreCase))
            return null;

        return text.Length <= max ? text : throw new ArgumentException($"The {what} can be up to {max} characters.");
    }

    private static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private Task AuditAsync(string employeeId, string action) => _auditLog.LogPermissionChangeAsync(
        _http.HttpContext!.User, _current.CompanyId, $"payroll:payment:{employeeId}", action);
}
