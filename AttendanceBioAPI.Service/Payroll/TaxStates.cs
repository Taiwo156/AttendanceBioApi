namespace AttendanceBioAPI.Service.Payroll;

public sealed record TaxState(string Code, string Label);

/// <summary>Where PAYE is remitted: the 36 states and the Federal Capital Territory.</summary>
public static class TaxStates
{
    private static readonly string[] Names =
    [
        "Abia", "Adamawa", "Akwa Ibom", "Anambra", "Bauchi", "Bayelsa", "Benue", "Borno", "Cross River", "Delta",
        "Ebonyi", "Edo", "Ekiti", "Enugu", "Gombe", "Imo", "Jigawa", "Kaduna", "Kano", "Katsina", "Kebbi", "Kogi",
        "Kwara", "Lagos", "Nasarawa", "Niger", "Ogun", "Ondo", "Osun", "Oyo", "Plateau", "Rivers", "Sokoto",
        "Taraba", "Yobe", "Zamfara"
    ];

    // Only the board abbreviations we are sure of; the others show as "<name> State".
    private static readonly Dictionary<string, string> Boards = new()
    {
        ["Lagos"] = "LIRS", ["Ogun"] = "OGIRS", ["Rivers"] = "RIRS"
    };

    public static readonly IReadOnlyList<TaxState> All = Names
        .Select(name => new TaxState(
            name.ToUpperInvariant(), Boards.TryGetValue(name, out var board) ? $"{name} ({board})" : $"{name} State"))
        .Append(new TaxState("FCT", "FCT Abuja (FCT-IRS)"))
        .OrderBy(s => s.Label)
        .ToList();

    /// <summary>The stored value as a code. Older records hold variants such as "`KWARA" or "Abuja".</summary>
    public static string? Code(string? value)
    {
        var text = PayDetails.Text(value?.Replace("`", ""))?.ToUpperInvariant();
        return text is "ABUJA" or "FCT ABUJA" ? "FCT" : text;
    }

    public static string? Label(string? value) =>
        Code(value) is { } code ? All.FirstOrDefault(s => s.Code == code)?.Label ?? code : null;
}
