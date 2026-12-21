using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackgroundService;

public static class PrintLogLevel
{
    public const string Info = "Info";
    public const string Printed = "Printed";
    public const string Warning = "Warning";
    public const string Error = "Error";
}

public static class PrintTicketType
{
    public const string Invoice = "Invoice";
    public const string Kot = "KOT";
    public const string Service = "Service";
}

/// <summary>One entry of the print log: one JSON line in print-yyyy-MM-dd.jsonl.</summary>
public class PrintLogEntry
{
    public DateTime Time { get; set; }

    /// <summary>One of <see cref="PrintLogLevel"/>.</summary>
    public string Level { get; set; } = PrintLogLevel.Info;

    /// <summary>One of <see cref="PrintTicketType"/>.</summary>
    public string Type { get; set; } = PrintTicketType.Service;

    public string Message { get; set; } = string.Empty;

    /// <summary>What to do about it.</summary>
    public string? Advice { get; set; }

    public string? Invoice { get; set; }
    public string? OrderNo { get; set; }
    public string? Kitchen { get; set; }
    public string? Printer { get; set; }

    /// <summary>Technical detail for support.</summary>
    public string? Detail { get; set; }
}

/// <summary>A ticket that could not be printed and is tried again.</summary>
public class FailedPrint
{
    public string Type { get; set; } = string.Empty;
    public string Invoice { get; set; } = string.Empty;
    public string OrderNo { get; set; } = string.Empty;
    public string? Kitchen { get; set; }
    public string? Printer { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Advice { get; set; }
    public int Attempts { get; set; }
    public DateTime FirstFailedAt { get; set; }
    public DateTime NextTryAt { get; set; }
}

/// <summary>A printer named in Printer Setup (areas) or Kitchen Management, and its state in Windows.</summary>
public class PrinterHealth
{
    public string Name { get; set; } = string.Empty;
    public List<string> UsedBy { get; set; } = new();
    public bool Ok { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Advice { get; set; }

    /// <summary>Tickets in the printer's Windows queue: handed over, but not on paper yet.</summary>
    public int QueuedJobs { get; set; }
}

public static class PrintServiceState
{
    public const string Off = "Off";
    public const string Starting = "Starting";
    public const string Running = "Running";

    /// <summary>Another copy of the web application holds the print lock and does the printing.</summary>
    public const string Standby = "Standby";

    public const string Error = "Error";
}

public class PrintServiceStatus
{
    /// <summary>One of <see cref="PrintServiceState"/>.</summary>
    public string State { get; set; } = PrintServiceState.Starting;

    /// <summary>What is wrong, when the state is not Running.</summary>
    public string? Problem { get; set; }
    public string? Advice { get; set; }

    public DateTime ServerTime { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? LastCheckAt { get; set; }
    public DateTime? LastPrintedAt { get; set; }
    public int PendingInvoices { get; set; }
    public int PendingKots { get; set; }
    public int PrintedToday { get; set; }

    public string Server { get; set; } = string.Empty;

    /// <summary>The Windows account of the application pool: the one that must see the printers.</summary>
    public string Account { get; set; } = string.Empty;

    public string LogFolder { get; set; } = string.Empty;

    /// <summary>Why the log file could not be written, if so.</summary>
    public string? LogProblem { get; set; }

    /// <summary>Set while tickets are saved as PDF instead of printed (PrintService:TestFolder).</summary>
    public string? TestFolder { get; set; }

    public List<FailedPrint> Failed { get; set; } = new();
    public List<PrinterHealth> Printers { get; set; } = new();

    /// <summary>Why the printers could not be read, if so.</summary>
    public string? PrintersProblem { get; set; }
}

public class TestPrintRequest
{
    [Required(ErrorMessage = "Choose a printer.")]
    public string Printer { get; set; } = string.Empty;
}
