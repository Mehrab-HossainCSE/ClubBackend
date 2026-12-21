using ClubManagement.Models.BackgroundService;

namespace ClubManagement.Data.Interfaces;

public interface IPrintRepository
{
    /// <summary>
    /// Opens a connection and takes the print lock on it. Null when another copy of the application holds the lock.
    /// The lock lasts as long as the connection, so a crashed copy frees it by itself.
    /// </summary>
    Task<IPrintSession?> TryOpenSessionAsync();

    /// <summary>The printer of every area and kitchen (needs no lock; the monitor reads it too).</summary>
    Task<PrintTargets> GetTargetsAsync();
}

/// <summary>The connection that holds the print lock; the print queue is read and marked through it.</summary>
public interface IPrintSession : IDisposable
{
    /// <summary>False once the connection, and with it the lock, is lost.</summary>
    bool IsOpen { get; }

    Task<List<PendingPrint>> GetPendingAsync();
    Task<List<InvoiceRow>> GetInvoiceAsync(PendingPrint order);
    Task<List<KotRow>> GetKotLinesAsync(PendingPrint order);
    Task MarkInvoicePrintedAsync(PendingPrint order);

    /// <summary>Marks only these lines, so a kitchen that failed is tried again without reprinting the others.</summary>
    Task MarkKotPrintedAsync(IReadOnlyCollection<decimal> salesIds);
}
