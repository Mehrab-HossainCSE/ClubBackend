using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>Rows of the Member Balance Report, Merged Invoice Print, Reconciliation comparison Report, QB Log Report and SMS Log Report. Reads only.</summary>
public interface IOtherReportRepository
{
    /// <summary>The categories that members have.</summary>
    Task<List<string>> GetMemberCategoriesAsync();

    Task<List<MemberBalanceRow>> GetMemberBalancesAsync(MemberBalanceFilter filter);

    /// <summary>Unpaid invoices of the card or membership number, oldest first.</summary>
    Task<List<MergeableInvoice>> GetUnpaidInvoicesAsync(string cardNo, DateTime from, DateTime to);

    /// <summary>The lines of the invoices that are not cancelled, in the order sold.</summary>
    Task<List<MergedInvoiceLine>> GetInvoiceLinesAsync(IReadOnlyCollection<string> invoices);

    /// <summary>Every stock reconciliation, latest first.</summary>
    Task<List<ReconciliationOption>> GetReconciliationsAsync();

    Task<List<ReconciliationComparisonRow>> GetReconciliationComparisonAsync(string latestNo, string previousNo);

    /// <summary>The lines sent to QuickBooks, or one row per posting.</summary>
    Task<List<QbLogRow>> GetQbLogAsync(QbLogFilter filter, bool summary);

    /// <summary>The SMS or e-mails sent to members, oldest first.</summary>
    Task<List<MessageLogRow>> GetMessageLogAsync(MessageLogFilter filter);
}
