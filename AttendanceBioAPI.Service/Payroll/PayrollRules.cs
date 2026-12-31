namespace AttendanceBioAPI.Service.Payroll;

/// <summary>Annual width of a tax band; the last band has no width (everything above).</summary>
public sealed record TaxBandRule(decimal? Width, decimal Rate);

/// <summary>How an earning is treated. Components not listed are taxable and not pensionable.</summary>
public sealed record ComponentRule(string Code, bool Taxable, bool Pensionable, bool NhfBase);

/// <summary>
/// The statutory figures a company pays under. Kept as data so a change in the law, or a branch
/// in another country, is a settings change and not a new release.
/// </summary>
public sealed record PayrollRules
{
    public string CountryCode { get; init; } = "NG";
    public string Currency { get; init; } = "NGN";
    public IReadOnlyList<TaxBandRule> Bands { get; init; } = [];
    public decimal RentReliefPercent { get; init; }
    public decimal RentReliefCap { get; init; }
    public decimal MinimumWageMonthly { get; init; }
    public decimal PensionEmployeePercent { get; init; }
    public decimal PensionEmployerPercent { get; init; }
    public decimal NhfPercent { get; init; }
    public decimal NsitfPercent { get; init; }
    public decimal ItfPercent { get; init; }
    public IReadOnlyList<ComponentRule> Components { get; init; } = [];

    /// <summary>Nigeria Tax Act 2025, in force from 1 January 2026.</summary>
    public static PayrollRules Nigeria2026() => new()
    {
        Bands =
        [
            new(800_000m, 0m), new(2_200_000m, 15m), new(9_000_000m, 18m),
            new(13_000_000m, 21m), new(25_000_000m, 23m), new(null, 25m)
        ],
        RentReliefPercent = 20m,
        RentReliefCap = 500_000m,
        MinimumWageMonthly = 70_000m,
        PensionEmployeePercent = 8m,
        PensionEmployerPercent = 10m,
        NhfPercent = 2.5m,
        NsitfPercent = 1m,
        ItfPercent = 1m,
        Components =
        [
            new("BASIC", true, true, true),
            new("HOUSING", true, true, false),
            new("TRANSPORT", true, true, false)
        ]
    };

    public ComponentRule Component(string code) =>
        Components.FirstOrDefault(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase))
        ?? new ComponentRule(code, true, false, false);

    public void Validate()
    {
        if (Bands is not { Count: > 0 and <= 12 })
            throw new ArgumentException("Add between 1 and 12 tax bands.");

        for (var i = 0; i < Bands.Count; i++)
        {
            var band = Bands[i];
            var last = i == Bands.Count - 1;

            if (last != (band.Width is null))
                throw new ArgumentException("Every tax band needs a width, except the last one.");
            if (band.Width is <= 0 or > 1_000_000_000_000m)
                throw new ArgumentException($"Band {i + 1}: the width must be above zero.");
            if (band.Rate is < 0 or > 100)
                throw new ArgumentException($"Band {i + 1}: the rate must be between 0 and 100.");
        }

        var percents = new[]
        {
            RentReliefPercent, PensionEmployeePercent, PensionEmployerPercent, NhfPercent, NsitfPercent, ItfPercent
        };
        if (percents.Any(p => p is < 0 or > 100))
            throw new ArgumentException("Percentages must be between 0 and 100.");

        if (RentReliefCap < 0 || MinimumWageMonthly < 0)
            throw new ArgumentException("Amounts cannot be negative.");

        if (string.IsNullOrWhiteSpace(Currency) || Currency.Length > 10)
            throw new ArgumentException("Enter a currency code, for example NGN.");

        if (Components is null || Components.Count > 300 || Components.Any(c => string.IsNullOrWhiteSpace(c.Code)))
            throw new ArgumentException("The component settings are not valid.");
    }
}
