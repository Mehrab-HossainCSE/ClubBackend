using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

/// <summary>Reports > Member Balance Report, Merged Invoice Print, Reconciliation comparison Report, QB Log Report and SMS Log Report.</summary>
public interface IOtherReportService
{
    Task<MemberBalanceLookups> GetMemberBalanceLookupsAsync();
    Task<Result<SalesReportPage>> GetMemberBalanceAsync(MemberBalanceRequest request, string generatedBy);

    /// <summary>The unpaid invoices of a card or membership number that can be merged.</summary>
    Task<Result<List<MergeableInvoice>>> GetUnpaidInvoicesAsync(string? cardNo, DateTime? from, DateTime? to);
    Task<Result<SalesReportPage>> GetMergedInvoiceAsync(MergedInvoiceRequest request, string generatedBy);

    Task<List<ReconciliationOption>> GetReconciliationsAsync();
    Task<Result<SalesReportPage>> GetReconciliationComparisonAsync(ReconciliationComparisonRequest request, string generatedBy);

    Task<Result<SalesReportPage>> GetQbLogAsync(QbLogRequest request, string generatedBy);

    /// <summary>The members to choose from in the SMS Log Report.</summary>
    Task<List<MemberLedgerEmailMember>> GetMembersAsync();
    Task<Result<SalesReportPage>> GetMessageLogAsync(MessageLogRequest request, string generatedBy);
}
