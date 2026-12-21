using System.Globalization;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Fonts;

namespace ClubManagement.Api.Services;

/// <summary>
/// A report as an A4 PDF that looks like the HTML report: company heading with logo, title, filters, the table with its
/// headings repeated on every page, and page numbers.
/// </summary>
public class ReportPdfWriter : IReportPdfWriter
{
    private const double MarginMm = 12;
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static readonly Color Line = Color.FromRgb(0xB9, 0xC4, 0xBD);
    private static readonly Color HeadFill = Color.FromRgb(0xEE, 0xF3, 0xF0);
    private static readonly Color GroupFill = Color.FromRgb(0xF6, 0xF0, 0xE3);
    private static readonly Color InnerGroupFill = Color.FromRgb(0xFB, 0xF8, 0xF1);
    private static readonly Color TotalFill = Color.FromRgb(0xFA, 0xFA, 0xFA);

    private readonly CompanyLogoStorage _logos;
    private readonly ILogger<ReportPdfWriter> _logger;

    static ReportPdfWriter()
    {
        GlobalFontSettings.UseWindowsFontsUnderWindows = true;
    }

    public ReportPdfWriter(CompanyLogoStorage logos, ILogger<ReportPdfWriter> logger)
    {
        _logos = logos;
        _logger = logger;
    }

    public byte[] Write(SalesReportPage report, IReadOnlyList<(string Label, string Value)> filters)
    {
        var logo = _logos.Find(report.Company.LogoUrl);
        try
        {
            return Render(report, filters, logo);
        }
        catch (Exception ex) when (logo is not null)
        {
            // A picture format the PDF library can't read (e.g. WebP): the statement still goes out, without the logo.
            _logger.LogWarning(ex, "Report PDF: the company logo could not be used.");
            return Render(report, filters, null);
        }
    }

    private static byte[] Render(SalesReportPage report, IReadOnlyList<(string Label, string Value)> filters, string? logo)
    {
        var document = new Document();
        document.Info.Title = report.Title;
        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = "Arial";
        normal.Font.Size = 8;

        var section = document.AddSection();
        section.PageSetup = document.DefaultPageSetup.Clone();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.Orientation = report.Landscape ? Orientation.Landscape : Orientation.Portrait;
        section.PageSetup.LeftMargin = section.PageSetup.RightMargin = section.PageSetup.TopMargin = Unit.FromMillimeter(MarginMm);
        section.PageSetup.BottomMargin = Unit.FromMillimeter(16);
        section.PageSetup.FooterDistance = Unit.FromMillimeter(8);
        var width = (report.Landscape ? 297 : 210) - 2 * MarginMm;

        AddHeading(section, report, filters, logo, width);
        AddTable(section, report, width);

        var footer = section.Footers.Primary.AddParagraph();
        footer.Format.TabStops.AddTabStop(Unit.FromMillimeter(width), TabAlignment.Right);
        footer.AddText($"Printed {report.GeneratedAt.ToString("dd MMM yyyy, h:mm tt", Invariant)}");
        footer.AddTab();
        footer.AddText("Page ");
        footer.AddPageField();
        footer.AddText(" of ");
        footer.AddNumPagesField();

        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var output = new MemoryStream();
        renderer.PdfDocument.Save(output, false);
        return output.ToArray();
    }

    private static void AddHeading(Section section, SalesReportPage report, IReadOnlyList<(string Label, string Value)> filters, string? logo, double width)
    {
        const double logoWidth = 32;
        var head = section.AddTable();
        head.AddColumn(Unit.FromMillimeter(logoWidth));
        head.AddColumn(Unit.FromMillimeter(width - 2 * logoWidth)).Format.Alignment = ParagraphAlignment.Center;
        head.AddColumn(Unit.FromMillimeter(logoWidth));
        var row = head.AddRow();
        row.VerticalAlignment = VerticalAlignment.Center;
        row.BottomPadding = Unit.FromMillimeter(2);
        row.Borders.Bottom.Width = 1;
        if (logo is not null)
        {
            var picture = row.Cells[0].AddParagraph().AddImage(logo);
            picture.LockAspectRatio = true;
            picture.Height = Unit.FromMillimeter(15);
        }
        var name = row.Cells[1].AddParagraph(report.Company.CompanyName);
        name.Format.Font.Size = 14;
        name.Format.Font.Bold = true;
        if (report.Company.CompanyAddress.Trim().Length > 0)
        {
            row.Cells[1].AddParagraph(report.Company.CompanyAddress);
        }
        if (report.Company.VATRegNo.Trim().Length > 0)
        {
            row.Cells[1].AddParagraph($"VAT Reg. No: {report.Company.VATRegNo}");
        }

        var title = section.AddParagraph(report.Title.ToUpperInvariant());
        title.Format.Alignment = ParagraphAlignment.Center;
        title.Format.Font.Size = 11;
        title.Format.Font.Bold = true;
        title.Format.SpaceBefore = Unit.FromMillimeter(3);
        title.Format.SpaceAfter = Unit.FromMillimeter(2);

        var line = section.AddParagraph();
        line.Format.SpaceAfter = Unit.FromMillimeter(2);
        for (var i = 0; i < filters.Count; i++)
        {
            line.AddFormattedText($"{(i > 0 ? "     " : "")}{filters[i].Label}: ", TextFormat.Bold);
            line.AddText(filters[i].Value);
        }
    }

    private static void AddTable(Section section, SalesReportPage report, double width)
    {
        var table = section.AddTable();
        table.Borders.Color = Line;
        table.Borders.Width = 0.4;
        table.LeftPadding = table.RightPadding = Unit.FromMillimeter(1);
        table.TopPadding = table.BottomPadding = Unit.FromMillimeter(0.5);

        var widths = ColumnWidths(report, width);
        for (var i = 0; i < widths.Length; i++)
        {
            table.AddColumn(Unit.FromMillimeter(widths[i])).Format.Alignment =
                IsNumeric(report.Columns[i].Kind) ? ParagraphAlignment.Right : ParagraphAlignment.Left;
        }

        var head = table.AddRow();
        head.HeadingFormat = true; // repeats on every page
        head.Shading.Color = HeadFill;
        head.Format.Font.Bold = true;
        head.Format.Alignment = ParagraphAlignment.Center;
        head.VerticalAlignment = VerticalAlignment.Bottom;
        for (var i = 0; i < report.Columns.Count; i++)
        {
            head.Cells[i].AddParagraph(report.Columns[i].Title);
        }

        foreach (var line in report.Lines)
        {
            var row = table.AddRow();
            if (line.Kind == SalesReportLineKind.Group)
            {
                row.Shading.Color = line.Level == 0 ? GroupFill : InnerGroupFill;
                row.Format.Font.Bold = true;
                row.KeepWith = 1; // never the last line of a page
                row.Cells[0].MergeRight = report.Columns.Count - 1;
                row.Cells[0].AddParagraph(line.Label ?? string.Empty).Format.Alignment = ParagraphAlignment.Left;
            }
            else if (line.Kind == SalesReportLineKind.Subtotal)
            {
                AddTotal(row, report, line.Label ?? string.Empty, line.Cells ?? Array.Empty<object?>());
                row.Shading.Color = TotalFill;
            }
            else
            {
                for (var i = 0; i < line.Cells!.Length; i++)
                {
                    row.Cells[i].AddParagraph(Text(line.Cells[i], report.Columns[i].Kind));
                }
            }
        }

        if (report.GrandTotal is not null)
        {
            var row = table.AddRow();
            AddTotal(row, report, "Grand total", report.GrandTotal);
            row.Borders.Top.Width = 1;
            row.Borders.Top.Color = Colors.Black;
        }
    }

    /// <summary>The label covers the columns before the first total, as on the page.</summary>
    private static void AddTotal(Row row, SalesReportPage report, string label, object?[] cells)
    {
        row.Format.Font.Bold = true;
        var first = Array.FindIndex(cells, c => c is not null);
        var span = first < 0 ? cells.Length : Math.Max(1, first);
        row.Cells[0].MergeRight = span - 1;
        row.Cells[0].AddParagraph(label).Format.Alignment = ParagraphAlignment.Right;
        for (var i = span; i < cells.Length; i++)
        {
            row.Cells[i].AddParagraph(Text(cells[i], report.Columns[i].Kind));
        }
    }

    /// <summary>Fixed widths for dates and figures; text columns share the rest by how much they hold.</summary>
    private static double[] ColumnWidths(SalesReportPage report, double width)
    {
        var rows = report.Lines.Where(l => l.Kind == SalesReportLineKind.Row).ToList();
        var result = new double[report.Columns.Count];
        var weights = new double[report.Columns.Count];
        for (var i = 0; i < result.Length; i++)
        {
            var index = i;
            result[i] = report.Columns[i].Kind switch
            {
                SalesReportColumnKind.Money => 25,
                SalesReportColumnKind.Quantity or SalesReportColumnKind.Number or SalesReportColumnKind.Decimal4 => 20,
                SalesReportColumnKind.Date => 20,
                SalesReportColumnKind.DateTime => 32,
                _ => 0
            };
            if (result[i] == 0)
            {
                var longest = rows.Select(r => (r.Cells![index] as string)?.Length ?? 0).DefaultIfEmpty().Max();
                weights[i] = Math.Clamp(Math.Max(longest, report.Columns[i].Title.Length), 8, 40);
            }
        }
        var left = width - result.Sum();
        var total = weights.Sum();
        for (var i = 0; i < result.Length; i++)
        {
            if (weights[i] > 0)
            {
                result[i] = left * weights[i] / total;
            }
        }
        return result;
    }

    private static bool IsNumeric(string kind) =>
        kind is SalesReportColumnKind.Money or SalesReportColumnKind.Quantity or SalesReportColumnKind.Number or SalesReportColumnKind.Decimal4;

    private static string Text(object? value, string kind) => value switch
    {
        null => string.Empty,
        DateTime date => date.ToString(kind == SalesReportColumnKind.DateTime ? "dd MMM yyyy, h:mm tt" : "dd MMM yyyy", Invariant),
        _ when kind == SalesReportColumnKind.Money => Convert.ToDecimal(value, Invariant).ToString("N2", Invariant),
        _ when kind == SalesReportColumnKind.Decimal4 => Convert.ToDecimal(value, Invariant).ToString("#,##0.####", Invariant),
        _ when IsNumeric(kind) => Convert.ToDecimal(value, Invariant).ToString("#,##0.###", Invariant),
        _ => Convert.ToString(value, Invariant) ?? string.Empty
    };
}
