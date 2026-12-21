using System.Text.Json;
using System.Text.Json.Serialization;
using ClubManagement.Models.BackgroundService;
using Microsoft.Extensions.Options;

namespace ClubManagement.Api.BackgroundService;

/// <summary>One invoice, or one kitchen's KOT of an order.</summary>
public class PrintTicket
{
    public PrintTicket(string type, PendingPrint order, string? kitchen = null)
    {
        Type = type;
        Order = order;
        Kitchen = kitchen;
    }

    public string Type { get; }
    public PendingPrint Order { get; }
    public string? Kitchen { get; }

    /// <summary>Known once the order is read.</summary>
    public string? Printer { get; set; }

    /// <summary>Also the name of the job in the Windows print queue.</summary>
    public string Key => $"{Type} {Order.OrderNo} {Order.Invoice} {Kitchen}".TrimEnd();
}

/// <summary>
/// What the print service is doing, for the print monitor of the Front Office dashboard, and its log: one file per day, one JSON line per event.
/// Thread-safe: the service writes, web requests read.
/// </summary>
public class PrintMonitor
{
    private static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    private readonly object _lock = new();
    private readonly PrintServiceSettings _settings;
    private readonly ILogger<PrintMonitor> _logger;
    private readonly Dictionary<string, FailedPrint> _failed = new();
    private readonly DateTime _startedAt = DateTime.Now;
    private readonly string _logFolder;

    private string _state = PrintServiceState.Starting;
    private string? _problem;
    private string? _advice;
    private string? _logProblem;
    private DateTime? _lastCheckAt;
    private int _pendingInvoices;
    private int _pendingKots;
    private DateTime _cleanedOn;

    public PrintMonitor(IOptions<PrintServiceSettings> settings, ILogger<PrintMonitor> logger)
    {
        _settings = settings.Value;
        _logger = logger;
        _logFolder = _settings.LogFolder.Length > 0
            ? _settings.LogFolder
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "ClubManagement", "PrintService");
    }

    // ---------- Written by the service ----------

    /// <summary>Logged only when something changed, so a lasting problem gives one entry, not one every few seconds.</summary>
    public void SetState(string state, string? problem = null, string? advice = null, Exception? error = null)
    {
        string? recoveredFrom;
        lock (_lock)
        {
            if (_state == state && _problem == problem) return;
            recoveredFrom = _state == PrintServiceState.Error ? _problem : null;
            (_state, _problem, _advice) = (state, problem, advice);
        }

        Write(new PrintLogEntry
        {
            Level = state == PrintServiceState.Error ? PrintLogLevel.Error : PrintLogLevel.Info,
            Message = problem ?? (recoveredFrom != null ? $"Printing works again. Solved: {recoveredFrom}" : $"Print service: {state}"),
            Advice = advice,
            Detail = error?.ToString()
        });
    }

    /// <summary>The queue was read. Failed tickets that are no longer waiting (printed or marked elsewhere) are forgotten.</summary>
    public void QueueChecked(IReadOnlyCollection<PendingPrint> pending)
    {
        lock (_lock)
        {
            _lastCheckAt = DateTime.Now;
            _pendingInvoices = pending.Count(p => p.InvoicePending);
            _pendingKots = pending.Count(p => p.KotPending);
            foreach (var (key, failed) in _failed.ToList())
            {
                var waiting = pending.Any(p => p.OrderNo == failed.OrderNo && p.Invoice == failed.Invoice
                    && (failed.Type == PrintTicketType.Invoice ? p.InvoicePending : p.KotPending));
                if (!waiting) _failed.Remove(key);
            }
        }
    }

    /// <summary>False while a failed ticket waits for its next try. The other tickets go on meanwhile.</summary>
    public bool IsDue(PrintTicket ticket)
    {
        lock (_lock)
        {
            return !_failed.TryGetValue(ticket.Key, out var failed) || failed.NextTryAt <= DateTime.Now;
        }
    }

    /// <summary>Tries again after 10, 20, 40 and then every 60 seconds. Logged once per reason, not on every try.</summary>
    public void Failed(PrintTicket ticket, Exception error)
    {
        var (reason, advice) = PrintException.Explain(error);
        bool isNew;
        lock (_lock)
        {
            if (!_failed.TryGetValue(ticket.Key, out var failed))
            {
                _failed[ticket.Key] = failed = new FailedPrint
                {
                    Type = ticket.Type,
                    Invoice = ticket.Order.Invoice,
                    OrderNo = ticket.Order.OrderNo,
                    Kitchen = ticket.Kitchen,
                    FirstFailedAt = DateTime.Now
                };
            }
            isNew = failed.Reason != reason;
            failed.Printer = ticket.Printer;
            failed.Reason = reason;
            failed.Advice = advice;
            failed.NextTryAt = DateTime.Now.AddSeconds(Math.Min(60, 10 * Math.Pow(2, Math.Min(failed.Attempts, 3))));
            failed.Attempts++;
        }
        if (isNew) Write(ticket, PrintLogLevel.Error, reason, advice, error is PrintException ? null : error.ToString());
    }

    /// <summary>The ticket needs no more tries. Returns how often it failed before.</summary>
    public int Resolved(PrintTicket ticket)
    {
        lock (_lock)
        {
            return _failed.Remove(ticket.Key, out var failed) ? failed.Attempts : 0;
        }
    }

    public void Write(PrintTicket ticket, string level, string message, string? advice = null, string? detail = null) =>
        Write(new PrintLogEntry
        {
            Level = level,
            Type = ticket.Type,
            Message = message,
            Advice = advice,
            Invoice = ticket.Order.Invoice,
            OrderNo = ticket.Order.OrderNo,
            Kitchen = ticket.Kitchen,
            Printer = ticket.Printer,
            Detail = detail
        });

    /// <summary>Never throws: a full disk or missing permission must not stop printing. The monitor shows the problem.</summary>
    public void Write(PrintLogEntry entry)
    {
        entry.Time = DateTime.Now;
        _logger.Log(entry.Level switch
        {
            PrintLogLevel.Error => LogLevel.Error,
            PrintLogLevel.Warning => LogLevel.Warning,
            _ => LogLevel.Information
        }, "{Type} {Invoice} {Kitchen} {Printer}: {Message}", entry.Type, entry.Invoice, entry.Kitchen, entry.Printer, entry.Message);

        lock (_lock)
        {
            try
            {
                Directory.CreateDirectory(_logFolder);
                if (_cleanedOn != entry.Time.Date) DeleteOldLogs(entry.Time.Date);
                File.AppendAllText(LogFile(entry.Time), JsonSerializer.Serialize(entry, Json) + Environment.NewLine);
                _logProblem = null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logProblem = ex.Message;
                _logger.LogError(ex, "The print log could not be written to {Folder}", _logFolder);
            }
        }
    }

    private void DeleteOldLogs(DateTime today)
    {
        foreach (var file in Directory.GetFiles(_logFolder, "print-*.jsonl"))
        {
            if (File.GetLastWriteTime(file) < today.AddDays(-_settings.LogRetentionDays)) File.Delete(file);
        }
        _cleanedOn = today;
    }

    // ---------- Read by the monitor page ----------

    /// <summary>The service state; the printers are filled in by the caller.</summary>
    public PrintServiceStatus GetStatus()
    {
        var printed = ReadLog(DateTime.Today).Where(e => e.Level == PrintLogLevel.Printed).ToList();
        lock (_lock)
        {
            var status = new PrintServiceStatus
            {
                State = _state,
                Problem = _problem,
                Advice = _advice,
                ServerTime = DateTime.Now,
                StartedAt = _startedAt,
                LastCheckAt = _lastCheckAt,
                LastPrintedAt = printed.FirstOrDefault()?.Time,
                PendingInvoices = _pendingInvoices,
                PendingKots = _pendingKots,
                PrintedToday = printed.Count,
                Server = Environment.MachineName,
                Account = $"{Environment.UserDomainName}\\{Environment.UserName}",
                LogFolder = _logFolder,
                LogProblem = _logProblem,
                TestFolder = _settings.TestFolder.Length > 0 ? _settings.TestFolder : null,
                Failed = _failed.Values.OrderBy(f => f.FirstFailedAt).ToList()
            };

            // The queue is read every few seconds, and at least once per print timeout while tickets print.
            var silent = TimeSpan.FromSeconds(_settings.IntervalSeconds + _settings.PrintTimeoutSeconds + 60);
            if (_state == PrintServiceState.Running && DateTime.Now - (_lastCheckAt ?? _startedAt) > silent)
            {
                status.State = PrintServiceState.Error;
                status.Problem = "The print service has stopped checking for orders.";
                status.Advice = "Recycle the application pool of the web application in IIS.";
            }
            return status;
        }
    }

    /// <summary>The log of a day, newest first.</summary>
    public List<PrintLogEntry> ReadLog(DateTime day)
    {
        var entries = new List<PrintLogEntry>();
        lock (_lock)
        {
            if (!File.Exists(LogFile(day))) return entries;
            foreach (var line in File.ReadLines(LogFile(day)))
            {
                try
                {
                    if (JsonSerializer.Deserialize<PrintLogEntry>(line) is { } entry) entries.Add(entry);
                }
                catch (JsonException)
                {
                    // A line cut off by a crash or power loss.
                }
            }
        }
        entries.Reverse();
        return entries;
    }

    /// <summary>Makes every failed ticket due at once.</summary>
    public int RetryNow()
    {
        lock (_lock)
        {
            foreach (var failed in _failed.Values) failed.NextTryAt = DateTime.Now;
            return _failed.Count;
        }
    }

    private string LogFile(DateTime day) => Path.Combine(_logFolder, $"print-{day:yyyy-MM-dd}.jsonl");
}
