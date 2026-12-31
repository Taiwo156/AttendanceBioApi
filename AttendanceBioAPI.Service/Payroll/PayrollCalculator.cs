namespace AttendanceBioAPI.Service.Payroll;

/// <summary>A monthly earning or deduction.</summary>
public sealed record PayLine(string Code, decimal Amount);

/// <summary>What is personal to an employee for tax and contributions.</summary>
public sealed record TaxProfile
{
    public decimal AnnualRent { get; init; }
    public bool PensionEnabled { get; init; } = true;
    public bool NhfEnabled { get; init; }
    public decimal VoluntaryPension { get; init; }          // monthly
    public decimal Nhis { get; init; }                      // monthly
    public decimal LifeAssurance { get; init; }             // yearly premium
    public decimal MortgageInterest { get; init; }          // yearly, owner-occupied home
}

public sealed record BandResult(decimal From, decimal? To, decimal Rate, decimal Amount, decimal Tax);

public sealed record PayResult
{
    public decimal GrossPay { get; init; }
    public decimal OneOffPay { get; init; }
    public decimal TaxablePay { get; init; }
    public decimal PensionBase { get; init; }
    public decimal Pension { get; init; }
    public decimal VoluntaryPension { get; init; }
    public decimal Nhf { get; init; }
    public decimal Nhis { get; init; }
    public decimal Paye { get; init; }
    public decimal OtherDeductions { get; init; }
    public decimal TotalDeductions { get; init; }
    public decimal NetPay { get; init; }

    public decimal AnnualGross { get; init; }
    public decimal AnnualTaxablePay { get; init; }
    public decimal AnnualDeductible { get; init; }
    public decimal AnnualRentRelief { get; init; }
    public decimal AnnualChargeableIncome { get; init; }
    public decimal AnnualTax { get; init; }
    public decimal EffectiveTaxRate { get; init; }
    public bool MinimumWageExempt { get; init; }
    public IReadOnlyList<BandResult> Bands { get; init; } = [];

    public decimal EmployerPension { get; init; }
    public decimal Nsitf { get; init; }
    public decimal Itf { get; init; }
    public decimal EmployerCost { get; init; }

    public IReadOnlyList<string> Warnings { get; init; } = [];
}

/// <summary>
/// Monthly pay from annualised figures: earnings, less pension and housing fund, less reliefs,
/// then PAYE through the progressive bands. No database and no clock, so it can be checked by hand.
/// </summary>
public static class PayrollCalculator
{
    private const int Months = 12;

    /// <param name="oneOff">
    /// Payments made this month only, such as a bonus. They are taxed once, on top of the year's regular pay,
    /// instead of being treated as if they were paid every month.
    /// </param>
    public static PayResult Calculate(
        PayrollRules rules, IReadOnlyList<PayLine> earnings, IReadOnlyList<PayLine> deductions, TaxProfile profile,
        IReadOnlyList<PayLine>? oneOff = null)
    {
        var extra = Round(oneOff?.Sum(e => e.Amount) ?? 0m);
        var extraTaxable = Round(oneOff?.Where(e => rules.Component(e.Code).Taxable).Sum(e => e.Amount) ?? 0m);
        var gross = Round(earnings.Sum(e => e.Amount));
        var taxable = Round(earnings.Where(e => rules.Component(e.Code).Taxable).Sum(e => e.Amount));
        var pensionBase = Round(earnings.Where(e => rules.Component(e.Code).Pensionable).Sum(e => e.Amount));
        var nhfBase = Round(earnings.Where(e => rules.Component(e.Code).NhfBase).Sum(e => e.Amount));

        var pension = profile.PensionEnabled ? Round(pensionBase * rules.PensionEmployeePercent / 100m) : 0m;
        var employerPension = profile.PensionEnabled ? Round(pensionBase * rules.PensionEmployerPercent / 100m) : 0m;
        var voluntary = Round(Math.Max(0m, profile.VoluntaryPension));
        var nhf = profile.NhfEnabled ? Round(nhfBase * rules.NhfPercent / 100m) : 0m;
        var nhis = Round(Math.Max(0m, profile.Nhis));

        var annualGross = gross * Months + extra;
        var annualTaxablePay = taxable * Months + extraTaxable;
        var annualDeductible = (pension + voluntary + nhf + nhis) * Months
            + Math.Max(0m, profile.LifeAssurance) + Math.Max(0m, profile.MortgageInterest);
        var rentRelief = Math.Min(
            Round(Math.Max(0m, profile.AnnualRent) * rules.RentReliefPercent / 100m), rules.RentReliefCap);
        var chargeable = Math.Max(0m, annualTaxablePay - annualDeductible - rentRelief);

        var exempt = annualGross > 0 && annualGross <= rules.MinimumWageMonthly * Months;
        var bands = ApplyBands(rules, exempt ? 0m : chargeable);
        var annualTax = Round(bands.Sum(b => b.Tax));
        var regular = Math.Max(0m, taxable * Months - annualDeductible - rentRelief);
        var regularTax = exempt ? 0m : Round(ApplyBands(rules, regular).Sum(b => b.Tax));
        var paye = Round(regularTax / Months + (annualTax - regularTax));
        var monthGross = gross + extra;

        var other = Round(deductions.Sum(d => d.Amount));
        var total = Round(pension + voluntary + nhf + nhis + paye + other);
        var net = Round(monthGross - total);
        var nsitf = Round(monthGross * rules.NsitfPercent / 100m);
        var itf = Round(monthGross * rules.ItfPercent / 100m);

        var warnings = new List<string>();
        if (gross > 0 && profile.PensionEnabled && pensionBase == 0)
            warnings.Add("No pensionable component (such as basic, housing or transport), so no pension is calculated.");
        if (profile.NhfEnabled && nhfBase == 0)
            warnings.Add("The housing fund is on, but there is no basic salary to calculate it from.");
        if (net < 0)
            warnings.Add("Deductions are more than the pay. Reduce the deductions.");
        if (gross > 0 && gross < rules.MinimumWageMonthly)
            warnings.Add("Gross pay is below the national minimum wage.");

        return new PayResult
        {
            GrossPay = monthGross,
            OneOffPay = extra,
            TaxablePay = taxable,
            PensionBase = pensionBase,
            Pension = pension,
            VoluntaryPension = voluntary,
            Nhf = nhf,
            Nhis = nhis,
            Paye = paye,
            OtherDeductions = other,
            TotalDeductions = total,
            NetPay = net,
            AnnualGross = annualGross,
            AnnualTaxablePay = annualTaxablePay,
            AnnualDeductible = annualDeductible,
            AnnualRentRelief = rentRelief,
            AnnualChargeableIncome = chargeable,
            AnnualTax = annualTax,
            EffectiveTaxRate = annualGross == 0 ? 0m : Round(annualTax / annualGross * 100m),
            MinimumWageExempt = exempt,
            Bands = bands,
            EmployerPension = employerPension,
            Nsitf = nsitf,
            Itf = itf,
            EmployerCost = Round(monthGross + employerPension + nsitf + itf),
            Warnings = warnings
        };
    }

    /// <summary>
    /// Finds the gross pay, split by the given percentages, that leaves the wanted take-home pay.
    /// </summary>
    public static (IReadOnlyList<PayLine> Earnings, PayResult Result) SolveForNet(
        PayrollRules rules, decimal targetNet, IReadOnlyList<PayLine> split,
        IReadOnlyList<PayLine> deductions, TaxProfile profile)
    {
        (IReadOnlyList<PayLine>, PayResult) At(decimal gross)
        {
            var lines = Split(gross, split);
            return (lines, Calculate(rules, lines, deductions, profile));
        }

        decimal low = 0m, high = Math.Max(1m, targetNet) * 2m;
        for (var i = 0; i < 30 && At(high).Item2.NetPay < targetNet; i++)
            high *= 2m;

        for (var i = 0; i < 80 && high - low > 0.01m; i++)
        {
            var middle = Round((low + high) / 2m);
            if (At(middle).Item2.NetPay < targetNet) low = middle;
            else high = middle;
        }

        return At(high);
    }

    /// <summary>Divides a gross amount by percentages; rounding differences go to the first line.</summary>
    public static IReadOnlyList<PayLine> Split(decimal gross, IReadOnlyList<PayLine> percentages)
    {
        var lines = percentages.Select(p => new PayLine(p.Code, Round(gross * p.Amount / 100m))).ToList();
        if (lines.Count > 0 && percentages.Sum(p => p.Amount) == 100m)
            lines[0] = lines[0] with { Amount = lines[0].Amount + Round(gross) - lines.Sum(l => l.Amount) };

        return lines;
    }

    private static List<BandResult> ApplyBands(PayrollRules rules, decimal income)
    {
        var results = new List<BandResult>(rules.Bands.Count);
        var from = 0m;

        foreach (var band in rules.Bands)
        {
            var to = from + band.Width;
            var inBand = Math.Max(0m, Math.Min(income, to ?? income) - from);
            results.Add(new BandResult(from, to, band.Rate, inBand, Round(inBand * band.Rate / 100m)));
            from = to ?? from;
        }

        return results;
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
