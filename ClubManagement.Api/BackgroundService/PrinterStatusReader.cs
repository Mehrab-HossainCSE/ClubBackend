using System.Management;
using System.Runtime.Versioning;
using ClubManagement.Models.BackgroundService;

namespace ClubManagement.Api.BackgroundService;

/// <summary>The state of the printers as Windows reports it (WMI, as the legacy service).</summary>
[SupportedOSPlatform("windows")]
public static class PrinterStatusReader
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>Every printer named in the setup, with the areas and kitchens that use it.</summary>
    public static List<PrinterHealth> Read(PrintTargets targets)
    {
        var installed = Query("SELECT Name, WorkOffline, PrinterStatus, DetectedErrorState FROM Win32_Printer", Describe)
            .ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);

        // A job is named "<printer>, <job number>".
        var jobs = Query("SELECT Name FROM Win32_PrintJob", job => Convert.ToString(job["Name"]) ?? "")
            .GroupBy(name => name[..Math.Max(0, name.LastIndexOf(','))], StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        var used = targets.Areas.Select(a => (a.PrinterName, UsedBy: $"Invoice: {a.Name}"))
            .Concat(targets.Kitchens.Select(k => (k.PrinterName, UsedBy: $"KOT: {k.Name}")))
            .Where(t => t.PrinterName.Length > 0);

        return used.GroupBy(t => t.PrinterName, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var printer = installed.GetValueOrDefault(g.Key) ?? new PrinterHealth
                {
                    Name = g.Key,
                    Status = "Not installed",
                    Advice = "Install it on the web server with exactly this name, or choose another printer in the setup."
                };
                printer.UsedBy = g.Select(t => t.UsedBy).ToList();
                printer.QueuedJobs = jobs.GetValueOrDefault(g.Key);
                return printer;
            })
            .OrderBy(p => p.Ok).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>One printer, right after a ticket went to it. Null when Windows doesn't say.</summary>
    public static PrinterHealth? Read(string printer)
    {
        try
        {
            var name = printer.Replace("\\", "\\\\").Replace("'", "\\'");
            return Query($"SELECT Name, WorkOffline, PrinterStatus, DetectedErrorState FROM Win32_Printer WHERE Name = '{name}'", Describe).FirstOrDefault();
        }
        catch (Exception)
        {
            return null;   // only extra information: the ticket is already in the queue
        }
    }

    private static List<T> Query<T>(string query, Func<ManagementBaseObject, T> read)
    {
        using var searcher = new ManagementObjectSearcher(query);
        searcher.Options.Timeout = Timeout;
        var result = new List<T>();
        foreach (var item in searcher.Get())
        {
            using (item) result.Add(read(item));
        }
        return result;
    }

    private static PrinterHealth Describe(ManagementBaseObject printer)
    {
        var offline = printer["WorkOffline"] is true;
        var status = Convert.ToInt32(printer["PrinterStatus"] ?? 0);
        var error = Convert.ToInt32(printer["DetectedErrorState"] ?? 0);

        // DetectedErrorState and PrinterStatus codes of Win32_Printer.
        var (text, advice) = error switch
        {
            _ when offline || status == 7 || error == 9 => ("Offline", "Check that the printer is switched on and its cable or network is connected."),
            4 => ("Out of paper", "Load paper into the printer."),
            6 => ("Out of ink or toner", "Replace the ink, toner or ribbon."),
            7 => ("Cover open", "Close the printer cover."),
            8 => ("Paper jam", "Remove the jammed paper."),
            11 => ("Output tray full", "Empty the output tray."),
            _ => ("Ready", null as string)
        };
        return new PrinterHealth { Name = Convert.ToString(printer["Name"]) ?? "", Ok = advice == null, Status = text, Advice = advice };
    }
}
