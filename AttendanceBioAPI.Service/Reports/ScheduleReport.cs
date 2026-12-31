using System.Drawing;
using DevExpress.XtraReports.UI;

namespace AttendanceBioAPI.Service.Reports;

/// <summary>A money column is totalled for each group and for the whole schedule.</summary>
public sealed record ScheduleColumn<T>(string Title, float Width, Func<T, string?>? Text, Func<T, decimal>? Amount = null)
{
    public static ScheduleColumn<T> Words(string title, float width, Func<T, string?> text) => new(title, width, text);
    public static ScheduleColumn<T> Sum(string title, float width, Func<T, decimal> amount) => new(title, width, null, amount);
}

/// <summary>
/// A numbered list with column titles on every page, optional groups with subtotals, and a grand total.
/// Lines must arrive already sorted by group.
/// </summary>
public class ScheduleReport<T> : TBioReport
{
    public ScheduleReport(
        ReportHeading heading, string title, bool landscape, IReadOnlyList<T> lines,
        IReadOnlyList<ScheduleColumn<T>> columns, Func<T, string>? group = null, string[]? signatures = null)
        : base(heading, title, landscape)
    {
        float[] widths = [4, .. columns.Select(c => c.Width)];
        var numeric = columns.Select((c, i) => (c, i)).Where(x => x.c.Amount is not null).Select(x => x.i + 1).ToArray();
        Grid NewGrid() => new(0, 0, Body, widths, numeric);

        var titles = NewGrid();
        titles.Add(["#", .. columns.Select(c => c.Title)], true, Navy, Color.White, height: 24);
        var header = new PageHeaderBand { HeightF = titles.Height };
        header.Controls.Add(titles.Build());

        string[] Totals(string label, IReadOnlyList<T> set)
        {
            var cells = columns.Select(c => c.Amount is null ? "" : Money(set.Sum(c.Amount))).ToList();
            cells[0] = label;
            return ["", .. cells];
        }

        var body = NewGrid();
        var number = 0;
        var groups = group is null
            ? [(Name: (string?)null, Lines: lines.ToList())]
            : lines.GroupBy(group).Select(g => (Name: (string?)g.Key, Lines: g.ToList())).ToList();

        foreach (var set in groups)
        {
            if (set.Name is not null)
                body.Add([$"{set.Name}  ·  {set.Lines.Count} employee(s)"], true, Mint, Navy, 9, 24);
            foreach (var line in set.Lines)
                body.Add([
                    (++number).ToString(),
                    .. columns.Select(c => c.Amount is null ? c.Text!(line) : Money(c.Amount(line)))
                ]);
            if (set.Name is not null)
                body.Add(Totals("Subtotal", set.Lines), true, Tint);
        }
        body.Add(Totals($"TOTAL ({lines.Count})", lines), true, Navy, Color.White, 9, 26);

        var detail = new DetailBand { HeightF = body.Height };
        detail.Controls.Add(body.Build());
        Bands.Add(header);
        Bands.Add(detail);

        if (signatures is not null)
            Bands.Add(SignOff(signatures));
    }

    private ReportFooterBand SignOff(string[] roles)
    {
        var band = new ReportFooterBand { HeightF = 90, KeepTogether = true };
        var width = Body / roles.Length;
        for (var i = 0; i < roles.Length; i++)
        {
            band.Controls.Add(new XRPanel { BoundsF = new RectangleF(i * width, 56, width - 40, 1), BackColor = Ink });
            band.Controls.Add(Text($"{roles[i]} (name, signature, date)", i * width, 60, width - 40, 18, 7, false, Muted));
        }
        return band;
    }
}
