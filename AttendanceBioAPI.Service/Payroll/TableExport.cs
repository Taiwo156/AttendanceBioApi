using System.Globalization;
using System.Text;
using ClosedXML.Excel;

namespace AttendanceBioAPI.Service.Payroll;

/// <summary>A plain table as CSV or Excel. Text stays text, so account numbers keep their leading zeros.</summary>
internal static class TableExport
{
    public static byte[] Csv(IReadOnlyList<string> headers, IReadOnlyList<object?[]> rows)
    {
        var csv = new StringBuilder();
        foreach (var row in rows.Prepend(headers.Cast<object?>().ToArray()))
            csv.Append(string.Join(',', row.Select(Cell))).Append("\r\n");

        return new UTF8Encoding(false).GetBytes(csv.ToString());
    }

    private static string Cell(object? value)
    {
        var text = value switch
        {
            decimal amount => amount.ToString("0.00", CultureInfo.InvariantCulture),
            // Never starts with a formula character, so a spreadsheet will not run it.
            string s when s.Length > 0 && "=+-@\t\r".Contains(s[0]) => "'" + s,
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
        };

        return text.IndexOfAny([',', '"', '\r', '\n']) < 0 ? text : $"\"{text.Replace("\"", "\"\"")}\"";
    }

    public static byte[] Excel(string sheetName, IReadOnlyList<string> headers, IReadOnlyList<object?[]> rows, bool totals)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(sheetName);

        for (var c = 0; c < headers.Count; c++)
            sheet.Cell(1, c + 1).Value = headers[c];
        sheet.Row(1).Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(1);

        for (var r = 0; r < rows.Count; r++)
        {
            for (var c = 0; c < headers.Count; c++)
            {
                var cell = sheet.Cell(r + 2, c + 1);
                if (rows[r][c] is decimal amount)
                {
                    cell.Value = amount;
                    cell.Style.NumberFormat.Format = "#,##0.00";
                }
                else
                {
                    cell.Value = Convert.ToString(rows[r][c], CultureInfo.InvariantCulture) ?? string.Empty;
                }
            }
        }

        if (totals && rows.Count > 0)
        {
            var total = rows.Count + 2;
            sheet.Cell(total, 1).Value = "TOTAL";
            for (var c = 0; c < headers.Count; c++)
            {
                if (rows[0][c] is not decimal)
                    continue;
                sheet.Cell(total, c + 1).Value = rows.Sum(row => (decimal)row[c]!);
                sheet.Cell(total, c + 1).Style.NumberFormat.Format = "#,##0.00";
            }
            sheet.Row(total).Style.Font.Bold = true;
        }

        sheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
