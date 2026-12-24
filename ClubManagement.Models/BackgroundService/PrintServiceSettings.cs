namespace ClubManagement.Models.BackgroundService;

/// <summary>"PrintService" section: the background service that prints invoices and KOTs.</summary>
public class PrintServiceSettings
{
    public const string SectionName = "PrintService";

    /// <summary>Set per environment: appsettings.Production.json (server), appsettings.Development.json (debug). Only one copy per database prints at a time.</summary>
    public bool Enabled { get; set; }

    /// <summary>Wait between two checks for new orders (legacy: 2 seconds).</summary>
    public int IntervalSeconds { get; set; } = 2;

    /// <summary>A printer that doesn't accept a ticket within this time counts as not responding.</summary>
    public int PrintTimeoutSeconds { get; set; } = 30;

    /// <summary>Daily log files; empty = C:\ProgramData\ClubManagement\PrintService.</summary>
    public string LogFolder { get; set; } = string.Empty;

    public int LogRetentionDays { get; set; } = 30;

    /// <summary>
    /// When set, tickets are saved as PDF files in this folder instead of being printed (needs the Windows printer
    /// "Microsoft Print to PDF"). For trying it out; orders are still marked as printed. Empty in production.
    /// </summary>
    public string TestFolder { get; set; } = string.Empty;
}
