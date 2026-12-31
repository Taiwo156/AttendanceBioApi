using System.Drawing;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;

namespace AttendanceBioAPI.Service.Reports;

public sealed record PayItem(string Name, decimal Amount);

public sealed record YearToDate(decimal Gross, decimal Paye, decimal Pension, decimal Nhf, decimal Net);

public sealed record PayslipDocument
{
    public required string Reference { get; init; }
    public DateTime PaidOn { get; init; }
    public required string EmployeeName { get; init; }
    public required string EmployeeId { get; init; }
    public string? Designation { get; init; }
    public string? Department { get; init; }
    public string? Branch { get; init; }
    public string? BankName { get; init; }
    public string? MaskedAccount { get; init; }
    public required IReadOnlyList<PayItem> Earnings { get; init; }
    public required IReadOnlyList<PayItem> Deductions { get; init; }
    public decimal Gross { get; init; }
    public decimal TotalDeductions { get; init; }
    public decimal Net { get; init; }
    public decimal Paye { get; init; }
    public decimal AnnualGross { get; init; }
    public decimal AnnualPension { get; init; }
    public decimal AnnualChargeable { get; init; }
    public decimal AnnualTax { get; init; }
    public required IReadOnlyList<PayItem> EmployerContributions { get; init; }
    public decimal EmployerCost { get; init; }
    public required YearToDate YearToDate { get; init; }
}

/// <summary>A4 portrait payslip: who, what was earned and taken, the take-home, then how tax was worked out.</summary>
public sealed class PayslipReport : TBioReport
{
    public PayslipReport(ReportHeading heading, PayslipDocument slip) : base(heading, "Payslip", false)
    {
        var band = new DetailBand();
        var half = (Body - 20) / 2;
        var right = half + 20;

        // Who the slip is for.
        var who = new Grid(0, 0, half, [38, 62]);
        who.Add(["Employee", slip.EmployeeName], true);
        who.Add(["Employee ID", slip.EmployeeId]);
        who.Add(["Designation", slip.Designation ?? "-"]);
        who.Add(["Department", slip.Department ?? "-"]);
        var pay = new Grid(right, 0, half, [38, 62]);
        pay.Add(["Reference", slip.Reference]);
        pay.Add(["Pay date", Day(slip.PaidOn)]);
        pay.Add(["Branch", slip.Branch ?? "-"]);
        pay.Add(["Bank", slip.BankName is null ? "-" : $"{slip.BankName} {slip.MaskedAccount}"]);
        band.Controls.AddRange(new XRControl[] { who.Build(), pay.Build() });
        var y = Math.Max(who.Height, pay.Height) + 18;

        // Earnings beside deductions, with the totals level with each other.
        var lines = Math.Max(slip.Earnings.Count, slip.Deductions.Count);
        Grid Side(float x, string title, IReadOnlyList<PayItem> items, string totalLabel, decimal total)
        {
            var grid = new Grid(x, y, half, [62, 38], 1);
            grid.Add([title, "Amount (NGN)"], true, Navy, Color.White);
            for (var i = 0; i < lines; i++)
                grid.Add(i < items.Count ? [items[i].Name, Money(items[i].Amount)] : ["", ""]);
            grid.Add([totalLabel, Money(total)], true, Tint);
            return grid;
        }
        var earned = Side(0, "EARNINGS", slip.Earnings, "Gross pay", slip.Gross);
        var taken = Side(right, "DEDUCTIONS", slip.Deductions, "Total deductions", slip.TotalDeductions);
        band.Controls.AddRange(new XRControl[] { earned.Build(), taken.Build() });
        y += Math.Max(earned.Height, taken.Height) + 14;

        var net = new XRPanel { BoundsF = new RectangleF(0, y, Body, 48), BackColor = Mint };
        net.Controls.Add(new XRPanel { BoundsF = new RectangleF(0, 0, 6, 48), BackColor = Teal });
        net.Controls.Add(Text("NET PAY (NGN)", 20, 0, half, 48, 11, true, Navy));
        net.Controls.Add(Text(Money(slip.Net), right, 0, half - 14, 48, 18, true, Navy, TextAlignment.MiddleRight));
        band.Controls.Add(net);
        y += 66;

        var tax = new Grid(0, y, half, [62, 38], 1);
        tax.Add(["HOW YOUR TAX IS WORKED OUT", "A year"], true, Tint);
        tax.Add(["Gross pay", Money(slip.AnnualGross)]);
        tax.Add(["Less pension", Money(slip.AnnualPension)]);
        tax.Add(["Less other reliefs", Money(slip.AnnualGross - slip.AnnualPension - slip.AnnualChargeable)]);
        tax.Add(["Chargeable income", Money(slip.AnnualChargeable)], true);
        tax.Add(["Tax for the year", Money(slip.AnnualTax)]);
        tax.Add(["PAYE this month", Money(slip.Paye)], true);

        var employer = new Grid(right, y, half, [62, 38], 1);
        employer.Add(["PAID BY YOUR EMPLOYER", "This month"], true, Tint);
        foreach (var item in slip.EmployerContributions)
            employer.Add([item.Name, Money(item.Amount)]);
        employer.Add(["Total cost of employment", Money(slip.EmployerCost)], true);
        band.Controls.AddRange(new XRControl[] { tax.Build(), employer.Build() });
        y += Math.Max(tax.Height, employer.Height) + 18;

        var ytd = new Grid(0, y, Body, [1, 1, 1, 1, 1], 0, 1, 2, 3, 4);
        ytd.Add(["Gross to date", "PAYE to date", "Pension to date", "NHF to date", "Net to date"], false, Tint, Muted, 7);
        ytd.Add([
            Money(slip.YearToDate.Gross), Money(slip.YearToDate.Paye), Money(slip.YearToDate.Pension),
            Money(slip.YearToDate.Nhf), Money(slip.YearToDate.Net)
        ], true);
        band.Controls.Add(ytd.Build());

        band.HeightF = y + ytd.Height;
        Bands.Add(band);
    }
}
