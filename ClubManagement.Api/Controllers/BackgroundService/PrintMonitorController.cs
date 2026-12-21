using System.Runtime.Versioning;
using ClubManagement.Api.BackgroundService;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackgroundService;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackgroundService;

/// <summary>Print monitor on the Front Office dashboard: what the print service does, and why a ticket did not print.</summary>
[Authorize(Policy = AppModules.FrontOffice)]
[SupportedOSPlatform("windows")]
public class PrintMonitorController : ApiControllerBase
{
    private static readonly TimeSpan PrintersTimeout = TimeSpan.FromSeconds(5);

    private readonly PrintMonitor _monitor;
    private readonly IPrintRepository _repository;
    private readonly HtmlPrinter _printer;

    public PrintMonitorController(PrintMonitor monitor, IPrintRepository repository, HtmlPrinter printer)
    {
        _monitor = monitor;
        _repository = repository;
        _printer = printer;
    }

    /// <summary>Always answers, also while the database or Windows printing is down: that is when the page is needed.</summary>
    [HttpGet]
    public async Task<ActionResult<PrintServiceStatus>> Status()
    {
        var status = _monitor.GetStatus();
        try
        {
            status.Printers = await Task.Run(ReadPrintersAsync).WaitAsync(PrintersTimeout);   // opening a connection can block
        }
        catch (TimeoutException)
        {
            status.PrintersProblem = "The database or Windows did not answer in time.";
        }
        catch (Exception ex)
        {
            status.PrintersProblem = PrintException.Explain(ex).Reason;
        }
        return Ok(status);
    }

    private async Task<List<PrinterHealth>> ReadPrintersAsync()
    {
        var targets = await _repository.GetTargetsAsync();
        return PrinterStatusReader.Read(targets);
    }

    [HttpGet]
    public ActionResult<List<PrintLogEntry>> Log(DateTime date) => Ok(_monitor.ReadLog(date));

    [HttpPost]
    public IActionResult Retry()
    {
        var count = _monitor.RetryNow();
        return Ok(Result.Success(count == 0 ? "No failed tickets are waiting." : $"Trying {count} failed {(count == 1 ? "ticket" : "tickets")} again."));
    }

    /// <summary>Prints a small ticket the same way, and as the same Windows account, as the print service.</summary>
    [HttpPost]
    public async Task<IActionResult> TestPrint(TestPrintRequest request)
    {
        var printer = request.Printer.Trim();
        var targets = await _repository.GetTargetsAsync();
        if (!targets.Areas.Concat(targets.Kitchens).Any(t => t.PrinterName == printer))
            return BadRequest(Result.Fail("This printer is not used by any area or kitchen."));

        var entry = new PrintLogEntry { Printer = printer };
        try
        {
            var html = TicketHtml.Test(printer, await PrintWorker.GetHeadingAsync(HttpContext.RequestServices), Environment.MachineName, Environment.UserName, DateTime.Now);
            await _printer.PrintAsync(html, printer, $"Test {DateTime.Now:HHmmss}");
            entry.Message = $"Test ticket sent by {CurrentUserId}.";
            _monitor.Write(entry);
            return Ok(Result.Success($"Test ticket sent to '{printer}'."));
        }
        catch (Exception ex)
        {
            var (reason, advice) = PrintException.Explain(ex);
            entry.Level = PrintLogLevel.Error;
            entry.Message = $"Test ticket failed: {reason}";
            entry.Advice = advice;
            entry.Detail = ex is PrintException ? null : ex.ToString();
            _monitor.Write(entry);
            return BadRequest(Result.Fail($"{reason}\n{advice}"));
        }
    }
}
