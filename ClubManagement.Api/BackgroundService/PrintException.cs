using System.ComponentModel;
using System.Drawing.Printing;
using Microsoft.Data.SqlClient;

namespace ClubManagement.Api.BackgroundService;

/// <summary>A ticket cannot be printed: the reason, and what to do about it, in plain words.</summary>
public class PrintException : Exception
{
    public PrintException(string reason, string advice) : base(reason)
    {
        Advice = advice;
    }

    public string Advice { get; }

    private const string RetryNote = "Printing continues by itself once this is solved.";
    private const string SupportNote = "Send the technical detail of the log to Mediasoft support.";

    /// <summary>Reason and advice for any error (legacy FriendlyErrors).</summary>
    public static (string Reason, string Advice) Explain(Exception error) => error switch
    {
        PrintException e => (e.Message, e.Advice),
        SqlException { Number: -2 } => ("The database did not answer in time.", $"The SQL Server is busy or the network is slow. {RetryNote}"),
        SqlException { Number: 18456 } => ("The database refused the login.", "Check that the database is online, then the user and password of ConnectionStrings:DefaultConnection on the web server."),
        SqlException { Number: 4060 } => ("The database could not be opened.", "Check that the database is online and that the login may use it."),
        SqlException { Number: 1205 } => ("The database was busy with the same records.", RetryNote),
        // Class 20 and above: the connection itself failed or was cut.
        SqlException { Class: >= 20 } => ("The database server cannot be reached.", $"Check that the SQL Server computer is on and connected to the network. {RetryNote}"),
        SqlException e => ($"The database reported an error: {FirstLine(e)}", SupportNote),
        InvalidPrinterException => ("Windows cannot use this printer.", "Check that the printer still exists in Windows and that the application pool account may print on it."),
        // 1722 = RPC server unavailable: the Print Spooler service is stopped.
        Win32Exception { NativeErrorCode: 1722 } => ("The Windows Print Spooler is not running.", "Start the 'Print Spooler' service on the web server."),
        Win32Exception { NativeErrorCode: 5 } => ("Windows refused access to the printer.", "Give the application pool account the Print permission on this printer."),
        Win32Exception e => ($"Windows reported a printing error: {FirstLine(e)}", "Check the printer in Windows and restart the 'Print Spooler' service if needed."),
        _ => ($"Unexpected error: {FirstLine(error)}", SupportNote)
    };

    private static string FirstLine(Exception e) => e.Message.Split('\r', '\n')[0];
}
