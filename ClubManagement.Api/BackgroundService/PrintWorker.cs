using System.Runtime.Versioning;
using ClubManagement.Api.Services;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackgroundService;
using Microsoft.Extensions.Options;

namespace ClubManagement.Api.BackgroundService;

/// <summary>
/// The print service: finds orders marked for printing (Sale.IsInvoicePrint / IsPrinted = 'N'), prints the invoice on the
/// printer of its area and one KOT per kitchen, and marks what was printed. Runs inside the web application for as long as
/// it runs; IIS must keep the application always running (docs/print-service-iis-setup.ps1).
///
/// The rules come from the British Club print service (PrintJobs.PrintInvoieReport). What changed for reliability:
///  - a ticket that fails is tried again on its own; it no longer blocks the orders after it, nor invoices the KOTs;
///  - each kitchen's lines are marked once printed, so one failing kitchen doesn't reprint the KOT of the others;
///  - errors are never swallowed: nothing is marked as printed unless Windows accepted it.
/// </summary>
[SupportedOSPlatform("windows")]
public class PrintWorker : Microsoft.Extensions.Hosting.BackgroundService
{
    // Fixed in the legacy service.
    private const string ComplementaryCategory = "C19";   // printed free of charge
    private const string ShedDrinksCategory = "C7";       // ordered in the Shed: its KOT prints in the Shed, not in the kitchen
    private const string ShedArea = "Shed";

    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(10);

    private readonly PrintServiceSettings _settings;
    private readonly IPrintRepository _repository;
    private readonly HtmlPrinter _printer;
    private readonly PrintMonitor _monitor;
    private readonly IServiceScopeFactory _scopes;

    /// <summary>Printed, but the database could not be told (connection lost in between): only mark them, don't print again.</summary>
    private readonly HashSet<string> _printedNotMarked = new();

    public PrintWorker(IOptions<PrintServiceSettings> settings, IPrintRepository repository, HtmlPrinter printer, PrintMonitor monitor,
        IServiceScopeFactory scopes)
    {
        _settings = settings.Value;
        _repository = repository;
        _printer = printer;
        _monitor = monitor;
        _scopes = scopes;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_settings.Enabled)
        {
            _monitor.SetState(PrintServiceState.Off, "The print service is switched off on this server.",
                "Set PrintService:Enabled to true in appsettings.Production.json (server) or appsettings.Development.json (debug), and restart the web application.");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunSessionAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                // Nothing may end this loop: report it and start again with a new connection.
                var (reason, advice) = PrintException.Explain(ex);
                _monitor.SetState(PrintServiceState.Error, reason, advice, ex);
            }
            await DelayAsync(RetryDelay, stoppingToken);
        }
        _monitor.Write(new PrintLogEntry { Message = "Print service stopped: the web application is shutting down." });
    }

    /// <summary>Holds the print lock and prints until the application stops or the connection fails.</summary>
    private async Task RunSessionAsync(CancellationToken stop)
    {
        using var session = await _repository.TryOpenSessionAsync();
        if (session == null)
        {
            // Normal for a moment while IIS replaces the application by a new copy.
            _monitor.SetState(PrintServiceState.Standby, "Another copy of the web application is printing.",
                "This copy takes over when the other one stops. Open the monitor on the server that prints.");
            return;
        }

        while (!stop.IsCancellationRequested)
        {
            await PrintPendingAsync(session, stop);
            _monitor.SetState(PrintServiceState.Running);
            await DelayAsync(TimeSpan.FromSeconds(_settings.IntervalSeconds), stop);
        }
    }

    private static Task DelayAsync(TimeSpan time, CancellationToken stop) =>
        Task.Delay(time, stop).ContinueWith(_ => { }, TaskScheduler.Default);   // stopping is not an error

    private async Task PrintPendingAsync(IPrintSession session, CancellationToken stop)
    {
        var pending = await session.GetPendingAsync();
        _monitor.QueueChecked(pending);
        if (pending.Count == 0) return;

        // Read each time, so a change in Printer Setup or Company Setup applies at once.
        var targets = await _repository.GetTargetsAsync();
        TicketHeading heading;
        using (var scope = _scopes.CreateScope())
        {
            heading = await GetHeadingAsync(scope.ServiceProvider);
        }
        _monitor.SetState(PrintServiceState.Running);

        foreach (var order in pending)
        {
            if (stop.IsCancellationRequested) return;
            if (order.InvoicePending) await PrintInvoiceAsync(session, order, targets, heading);
            if (order.KotPending) await PrintKotAsync(session, order, targets, heading);
            _monitor.QueueChecked(pending);
        }
    }

    public static async Task<TicketHeading> GetHeadingAsync(IServiceProvider services)
    {
        var company = await services.GetRequiredService<ICompanyRepository>().GetAsync();
        return new TicketHeading(company?.CompanyName ?? "", services.GetRequiredService<CompanyLogoStorage>().Find(company?.ImageUrl));
    }

    private Task PrintInvoiceAsync(IPrintSession session, PendingPrint order, PrintTargets targets, TicketHeading heading) =>
        TryAsync(session, new PrintTicket(PrintTicketType.Invoice, order), async ticket =>
        {
            var rows = await session.GetInvoiceAsync(order);
            if (rows.Count == 0)
                throw new PrintException("The invoice has no lines.", "Check this order in the sales screen.");

            // Complementary items are free, except options that have a price.
            foreach (var row in rows.Where(r => r.CategoryId?.Trim() == ComplementaryCategory && (string.IsNullOrEmpty(r.OptionsID) || r.RPU <= 0)))
                row.RPU = 0;

            ticket.Printer = AreaPrinter(targets, rows[0].Area);
            await PrintAsync(ticket, TicketHtml.Invoice(rows, heading), () => session.MarkInvoicePrintedAsync(order));
            order.InvoicePending = false;
        });

    private Task PrintKotAsync(IPrintSession session, PendingPrint order, PrintTargets targets, TicketHeading heading) =>
        TryAsync(session, new PrintTicket(PrintTicketType.Kot, order), async orderTicket =>
        {
            var rows = await session.GetKotLinesAsync(order);
            var tickets = rows.GroupBy(r => (r.KitchenId, InShed: r.CategoryId?.Trim() == ShedDrinksCategory && r.Area?.Trim() == ShedArea));
            var allPrinted = true;
            foreach (var part in tickets)
            {
                var salesIds = part.Select(r => r.SalesID).ToList();
                var lines = KotLine.From(part);
                var kitchen = targets.Kitchens.FirstOrDefault(k => k.Id.ToString() == part.Key.KitchenId);
                if (lines.Count == 0 || kitchen == null)
                {
                    // Nothing to cook, or nobody to cook it. Marked as the legacy service did, but no longer silently.
                    await session.MarkKotPrintedAsync(salesIds);
                    if (lines.Count > 0)
                        _monitor.Write(orderTicket, PrintLogLevel.Warning,
                            $"No KOT for {string.Join(", ", lines.Select(l => l.Row.ItemName?.Trim()))}: the item has no kitchen.",
                            "Set its kitchen (Item Setup, or while adding an open item), then reprint the KOT.");
                    continue;
                }

                var ticket = new PrintTicket(PrintTicketType.Kot, order, part.Key.InShed ? $"{kitchen.Name} (Shed)" : kitchen.Name);
                allPrinted &= await TryAsync(session, ticket, async _ =>
                {
                    ticket.Printer = part.Key.InShed ? AreaPrinter(targets, ShedArea) : kitchen.PrinterName;
                    if (string.IsNullOrEmpty(ticket.Printer))
                        throw new PrintException($"Kitchen '{kitchen.Name}' has no printer.", "Choose its printer in Kitchen Management.");
                    await PrintAsync(ticket, TicketHtml.Kot(lines, kitchen.Name, heading, DateTime.Now), () => session.MarkKotPrintedAsync(salesIds));
                });
            }
            order.KotPending = !allPrinted;
        });

    private static string AreaPrinter(PrintTargets targets, string? areaName)
    {
        var name = areaName?.Trim() ?? "";
        if (name.Length == 0)
            throw new PrintException("The order has no area, so its printer is not known.", "Check this order in the sales screen.");
        var area = targets.Areas.FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new PrintException($"Area '{name}' does not exist.", "Add the area in Area Setup, or correct its name.");
        return area.PrinterName.Length > 0
            ? area.PrinterName
            : throw new PrintException($"Area '{name}' has no printer.", "Choose its printer in Printer Setup.");
    }

    /// <summary>
    /// True if it printed. A failure stays with this ticket; only a lost database connection stops the whole round.
    /// </summary>
    private async Task<bool> TryAsync(IPrintSession session, PrintTicket ticket, Func<PrintTicket, Task> print)
    {
        if (!_monitor.IsDue(ticket)) return false;
        try
        {
            await print(ticket);
            _monitor.Resolved(ticket);
            return true;
        }
        catch (Exception ex) when (session.IsOpen)
        {
            _monitor.Failed(ticket, ex);
            return false;
        }
    }

    private async Task PrintAsync(PrintTicket ticket, string html, Func<Task> markPrinted)
    {
        if (!_printedNotMarked.Contains(ticket.Key))
        {
            await _printer.PrintAsync(html, ticket.Printer!, ticket.Key);
            _printedNotMarked.Add(ticket.Key);
        }
        await markPrinted();
        _printedNotMarked.Remove(ticket.Key);

        var failures = _monitor.Resolved(ticket);
        var note = failures == 0 ? "" : $" after {failures} failed {(failures == 1 ? "try" : "tries")}";
        if (PrinterStatusReader.Read(ticket.Printer!) is { Ok: false } printer)
            _monitor.Write(ticket, PrintLogLevel.Warning, $"Sent to the printer{note}, but it is not ready: {printer.Status.ToLowerInvariant()}.",
                $"{printer.Advice} Windows prints the ticket when the printer is ready.");
        else
            _monitor.Write(ticket, PrintLogLevel.Printed, $"Printed{note}.");
    }
}
