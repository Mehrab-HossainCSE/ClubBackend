using System.Collections.Concurrent;
using System.Drawing.Printing;
using System.Runtime.Versioning;
using ClubManagement.Models.BackgroundService;
using Microsoft.Extensions.Options;
using TheArtOfDev.HtmlRenderer.Adapters.Entities;
using TheArtOfDev.HtmlRenderer.Core;

namespace ClubManagement.Api.BackgroundService;

/// <summary>Prints HTML on a Windows printer, without a browser or any window.</summary>
[SupportedOSPlatform("windows")]
public class HtmlPrinter
{
    private const string PdfPrinter = "Microsoft Print to PDF";
    private const int TicketWidth = 278;       // in 1/100 inch: the 72 mm an 80 mm receipt printer can print, less 1 mm at the edge
    private const int WidestRoll = 450;        // wider paper is a page printer (A4...), which keeps its own paper size

    private readonly PrintServiceSettings _settings;
    private readonly ILogger<HtmlPrinter> _logger;
    private readonly ConcurrentDictionary<string, (string Ticket, Task Task)> _running = new(StringComparer.OrdinalIgnoreCase);

    public HtmlPrinter(IOptions<PrintServiceSettings> settings, ILogger<HtmlPrinter> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    /// <summary>
    /// Hands the ticket to the Windows print queue. A printer that hangs is given up after the timeout and gets nothing
    /// new until it answers. If the ticket went through after all, trying the same ticket again does not print it twice.
    /// </summary>
    public async Task PrintAsync(string html, string printer, string ticket)
    {
        if (_running.TryGetValue(printer, out var earlier))
        {
            if (!earlier.Task.IsCompleted) throw NotResponding(printer);
            _running.TryRemove(printer, out _);
            if (earlier.Ticket == ticket && earlier.Task.IsCompletedSuccessfully) return;
        }

        var task = Task.Run(() => Print(html, printer, ticket));
        _running[printer] = (ticket, task);
        await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(_settings.PrintTimeoutSeconds)));
        if (!task.IsCompleted) throw NotResponding(printer);

        _running.TryRemove(printer, out _);
        await task;
    }

    private static PrintException NotResponding(string printer) => new(
        $"Printer '{printer}' is not responding.",
        "Check that it is switched on and connected. If it is, restart the 'Print Spooler' service on the web server.");

    private void Print(string html, string printer, string ticket)
    {
        using var document = new PrintDocument { DocumentName = ticket, PrintController = new StandardPrintController() };
        document.PrinterSettings.PrinterName = printer;
        if (!document.PrinterSettings.IsValid)
        {
            throw new PrintException(
                $"Printer '{printer}' is not installed on the web server.",
                "Install it on the server with exactly this name, or choose another printer in Printer Setup / Kitchen Management. "
                + $"It must be visible to the Windows account '{Environment.UserName}'.");
        }
        if (_settings.TestFolder.Length > 0) SaveAsPdf(document, ticket);

        // The layout uses CSS pixels (96 per inch); GdiGraphics scales them to the printer.
        var page = document.DefaultPageSettings;
        page.Margins = new Margins(0, 0, 0, 0);
        var isRoll = page.PaperSize.Width <= WidestRoll;
        var width = ToCss(Math.Min(page.PrintableArea.Width, TicketWidth));
        var pageHeight = isRoll ? 100_000 : ToCss(page.PrintableArea.Height);

        using var container = new HtmlContainerInt(GdiAdapter.Instance)
        {
            AvoidAsyncImagesLoading = true,
            AvoidImagesLateLoading = true,
            MaxSize = new RSize(width, 0),
            PageSize = new RSize(width, pageHeight)
        };
        // E.g. an unreadable logo: the ticket prints without it.
        container.RenderError += (_, e) => _logger.LogWarning(e.Exception, "Ticket {Ticket}: {Problem}", ticket, e.Message);
        container.SetHtml(html);
        using (var graphics = document.PrinterSettings.CreateMeasurementGraphics(page))
        {
            container.PerformLayout(new GdiGraphics(graphics, width, pageHeight));
        }

        if (isRoll)
        {
            // One page as long as the ticket plus 5 mm. Never shorter than wide: some drivers would turn the page.
            var length = (int)Math.Ceiling(container.ActualSize.Height / 96 * 100) + 20;
            page.PaperSize = new PaperSize("Ticket", page.PaperSize.Width, Math.Max(length, page.PaperSize.Width + 1));
        }

        double printed = 0;
        document.PrintPage += (_, e) =>
        {
            // A driver may not accept the length asked for: go by what the page really holds.
            var height = isRoll ? ToCss(e.Graphics!.VisibleClipBounds.Height) : pageHeight;
            container.PageSize = new RSize(width, height);
            container.ScrollOffset = new RPoint(0, -printed);
            container.PerformPaint(new GdiGraphics(e.Graphics!, width, height));
            printed += height;
            e.HasMorePages = printed < container.ActualSize.Height;
        };
        document.Print();
    }

    private void SaveAsPdf(PrintDocument document, string ticket)
    {
        Directory.CreateDirectory(_settings.TestFolder);
        document.PrinterSettings.PrinterName = PdfPrinter;
        document.PrinterSettings.PrintToFile = true;
        document.PrinterSettings.PrintFileName = Path.Combine(_settings.TestFolder,
            string.Join("_", $"{DateTime.Now:yyyyMMdd-HHmmss-fff} {ticket}.pdf".Split(Path.GetInvalidFileNameChars())));
    }

    private static double ToCss(float hundredthsOfInch) => hundredthsOfInch * 0.96;
}
