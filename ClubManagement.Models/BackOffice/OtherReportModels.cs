using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackOffice;

// Reports > Member Balance Report (legacy R024), Merged Invoice Print (R025), Reconciliation comparison Report (R028),
// QB Log Report (R032) and SMS Log Report (R034).
// All return a SalesReportPage: one page of rows with the totals of the whole report.

/// <summary>Which part of a report to send.</summary>
public class ReportPaging
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;

    /// <summary>True returns every row on one page, for printing.</summary>
    public bool AllPages { get; set; }

    /// <summary>True reads the database again; false may use the rows read when the report was generated.</summary>
    public bool Refresh { get; set; }
}

// ---------- Member Balance Report ----------

public class MemberBalanceRequest : ReportPaging
{
    public const string All = "ALL";
    public const string Active = "Active";
    public const string Inactive = "Inactive";
    public const string Debit = "Debit";
    public const string Credit = "Credit";

    /// <summary>False = legacy Balance Report; true = Balance Report 2: members with sales in the period, with the sales amount.</summary>
    public bool WithSales { get; set; }

    /// <summary>Everything up to today; the dates are not used.</summary>
    public bool UpToDate { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }

    /// <summary>Customer.PrvCusID or ALL.</summary>
    public string? MemberId { get; set; }

    /// <summary>Card or membership number.</summary>
    public string? CardNo { get; set; }

    /// <summary>Customer.CusCategory or ALL.</summary>
    public string? Category { get; set; }

    /// <summary>ALL, Active or Inactive.</summary>
    public string? Status { get; set; }

    /// <summary>ALL, Debit (below zero) or Credit (above zero).</summary>
    public string? Type { get; set; }
}

public class MemberBalanceLookups
{
    /// <summary>Master members only, as legacy SelectAllMasterMember.</summary>
    public List<MemberLedgerEmailMember> Members { get; set; } = new();
    public List<string> Categories { get; set; } = new();
}

/// <summary>The checked filters. ToString (every value) is the cache key.</summary>
public sealed record MemberBalanceFilter(
    bool WithSales, DateTime From, DateTime To, string MemberId, string CardNo, string Category, string Status, string Type);

public class MemberBalanceRow
{
    public string CardNo { get; set; } = string.Empty;
    public string MembershipNO { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;

    /// <summary>Invoices less returns in the period; Balance Report 2 only.</summary>
    public decimal SalesAmount { get; set; }

    /// <summary>The ledger lines of the period added up.</summary>
    public decimal Balance { get; set; }
}

// ---------- Merged Invoice Print ----------

/// <summary>An unpaid invoice of the member or of the family members with the same number.</summary>
public class MergeableInvoice
{
    public string Invoice { get; set; } = string.Empty;
    public DateTime SaleDT { get; set; }
    public string Area { get; set; } = string.Empty;
    public string MembershipNo { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;

    /// <summary>What the merged invoice will add for it: the lines that are not cancelled, with service charge and VAT.</summary>
    public decimal NetAmount { get; set; }
}

public class MergedInvoiceRequest : ReportPaging
{
    [Required(ErrorMessage = "Choose at least one invoice.")]
    [MinLength(1, ErrorMessage = "Choose at least one invoice.")]
    [MaxLength(1000, ErrorMessage = "Choose at most 1,000 invoices at once.")]
    public List<string> Invoices { get; set; } = new();
}

/// <summary>One line of a chosen invoice.</summary>
public class MergedInvoiceLine
{
    public string Invoice { get; set; } = string.Empty;
    public DateTime? SaleDT { get; set; }
    public string Area { get; set; } = string.Empty;
    public string TblNo { get; set; } = string.Empty;
    public string Waiter { get; set; } = string.Empty;
    public string WaiterName { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;
    public string MembershipNO { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;

    /// <summary>Sold less returned.</summary>
    public decimal SQty { get; set; }
    public decimal RPU { get; set; }
    public decimal TotalAmt { get; set; }
    public decimal ServiceCharge { get; set; }
    public decimal ScAmt { get; set; }
    public decimal VAT { get; set; }
}

// ---------- Reconciliation comparison Report ----------

/// <summary>A saved stock reconciliation.</summary>
public class ReconciliationOption
{
    public string No { get; set; } = string.Empty;
    public DateTime? Date { get; set; }

    /// <summary>Raw materials counted in it.</summary>
    public int Items { get; set; }
}

public class ReconciliationComparisonRequest : ReportPaging
{
    /// <summary>StockReconcilationNo of the first one; legacy always the latest.</summary>
    [Required(ErrorMessage = "Choose the latest reconciliation.")]
    [MaxLength(30, ErrorMessage = "Choose the latest reconciliation.")]
    public string LatestNo { get; set; } = string.Empty;

    /// <summary>StockReconcilationNo it is compared with; legacy always the one before the latest.</summary>
    [Required(ErrorMessage = "Choose the previous reconciliation.")]
    [MaxLength(30, ErrorMessage = "Choose the previous reconciliation.")]
    public string PreviousNo { get; set; } = string.Empty;
}

/// <summary>A raw material (and expiry date) counted in both reconciliations.</summary>
public class ReconciliationComparisonRow
{
    public int RawMeterialId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime? ExpireDate { get; set; }
    public decimal LatestStockQty { get; set; }
    public decimal LatestPhysicalQty { get; set; }
    public decimal LatestImbalanceQty { get; set; }
    public decimal PreviousStockQty { get; set; }
    public decimal PreviousPhysicalQty { get; set; }
    public decimal PreviousImbalanceQty { get; set; }
}

// ---------- QB Log Report ----------

public class QbLogRequest : ReportPaging
{
    /// <summary>What was posted, as the QuickBooks posting screen names it; compared without case.</summary>
    public static readonly IReadOnlyList<string> TransactionTypes = new[]
    {
        "Sales", "Purchase", "COGS", "TOPUP", "Venue Booking", "Venue Booking Refund", "Services", "Services Refund",
        "Event Tickets", "Event Tickets Refund", "Subscription"
    };

    /// <summary>False = every posted line (legacy Details); true = one row per posting (legacy Summary).</summary>
    public bool Summary { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }

    /// <summary>One of TransactionTypes or ALL.</summary>
    public string? TransactionType { get; set; }

    /// <summary>The status code QuickBooks returned; null = all.</summary>
    public int? StatusCode { get; set; }
}

/// <summary>The checked filters. ToString (every value) is the cache key.</summary>
public sealed record QbLogFilter(DateTime From, DateTime To, string TransactionType, int? StatusCode);

/// <summary>A line of QBJournalLineLog, or the lines of one posting added up.</summary>
public class QbLogRow
{
    public string RefNumber { get; set; } = string.Empty;
    public DateTime TxnDate { get; set; }
    public int QBStatusCode { get; set; }
    public string QBStatusMessage { get; set; } = string.Empty;
    public string JournalType { get; set; } = string.Empty;
    public string CreditAccount { get; set; } = string.Empty;
    public decimal CreditAmount { get; set; }
    public string DebitAccount { get; set; } = string.Empty;
    public decimal DebitAmount { get; set; }
    public string CreateBy { get; set; } = string.Empty;
    public DateTime? CreateDate { get; set; }
}

// ---------- SMS Log Report ----------

public class MessageLogRequest : ReportPaging
{
    public const string All = "ALL";
    public const string Success = "Success";
    public const string Failure = "Failure";

    /// <summary>False = legacy SMS LOG; true = legacy EMAIL LOG.</summary>
    public bool Email { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }

    /// <summary>ALL, Success or Failure.</summary>
    public string? Status { get; set; }

    /// <summary>Customer.PrvCusID or ALL.</summary>
    public string? MemberId { get; set; }

    /// <summary>Card or membership number.</summary>
    public string? CardNo { get; set; }
}

/// <summary>The checked filters. ToString (every value) is the cache key.</summary>
public sealed record MessageLogFilter(bool Email, DateTime From, DateTime To, string Status, string MemberId, string CardNo);

/// <summary>A sent (or failed) SMS or e-mail. The text of the message is not read.</summary>
public class MessageLogRow
{
    public string MembershipNo { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;

    /// <summary>The phone number or the e-mail address.</summary>
    public string SentTo { get; set; } = string.Empty;
    public DateTime? SaleDT { get; set; }
    public string InvoiceNo { get; set; } = string.Empty;

    /// <summary>"True" or "False", as the sender stored it.</summary>
    public string ResponseStatus { get; set; } = string.Empty;
    public string ResponseMessage { get; set; } = string.Empty;
}
