using System.Text.RegularExpressions;
using AttendanceBioAPI.Data.Models;

namespace AttendanceBioAPI.Service.Payroll;

/// <summary>Reads the bank details held on the employee record.</summary>
internal static class PayDetails
{
    /// <summary>Blank and the legacy "DEFAULT" placeholder both mean not set.</summary>
    public static string? Text(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.Trim().Equals("DEFAULT", StringComparison.OrdinalIgnoreCase)
            ? null : value.Trim();

    /// <summary>Why this person cannot be paid by bank transfer, or null when they can.</summary>
    public static string? BankIssue(StaffPayDetails? staff)
    {
        var problems = new List<string>();
        if (Text(staff?.BankName) is null)
            problems.Add("bank name not set");

        var account = Text(staff?.AccountNo);
        if (account is null)
            problems.Add("account number not set");
        else if (!Regex.IsMatch(account, "^[0-9]{10}$"))
            problems.Add("account number is not 10 digits");

        return problems.Count == 0 ? null : string.Join(", ", problems);
    }
}
