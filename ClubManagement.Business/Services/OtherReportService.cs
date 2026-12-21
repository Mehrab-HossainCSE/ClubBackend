using System.Globalization;
using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;
using static ClubManagement.Models.BackOffice.SalesReportColumnKind;

namespace ClubManagement.Business.Services;

/// <summary>
/// Reports > Member Balance Report (legacy frmMemberBalanceReport, R024), Merged Invoice Print (frmMergedInvoiceReprint, R025),
/// Reconciliation comparison Report (frmReconciliationComparisonController, R028), QB Log Report (frmQBLogReport, R032) and
/// SMS Log Report (frmSMSLogReport, R034). Columns, groups and totals are those of the Crystal reports CRMemberBalance,
/// CRMemberBalance2, rptMergedInvoice, RawMaterialReconciliationReport, QBLogReport, QBLogReportSummary, SMSLogReport and EmailLogReport.
/// </summary>
public class OtherReportService : IOtherReportService
{
    private const string All = MemberBalanceRequest.All;

    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <summary>Legacy start of "Upto date".</summary>
    private static readonly DateTime FirstDay = new(1900, 1, 1);

    /// <summary>From this year on an expiry date stands for "never" (the stock screens store 3000-01-01).</summary>
    private const int NoExpiryYear = 2900;

    private readonly IOtherReportRepository _reports;
    private readonly IMemberStatementRepository _members;
    private readonly IReportHeaderService _header;
    private readonly ISalesReportCache _cache;
    private readonly TimeProvider _clock;

    public OtherReportService(IOtherReportRepository reports, IMemberStatementRepository members, IReportHeaderService header,
        ISalesReportCache cache, TimeProvider clock)
    {
        _reports = reports;
        _members = members;
        _header = header;
        _cache = cache;
        _clock = clock;
    }

    private DateTime Now => _clock.GetLocalNow().DateTime;

    // ---------- Member Balance Report ----------

    public async Task<MemberBalanceLookups> GetMemberBalanceLookupsAsync() => new()
    {
        Members = await _members.GetMembersAsync(),
        Categories = await _reports.GetMemberCategoriesAsync()
    };

    public async Task<Result<SalesReportPage>> GetMemberBalanceAsync(MemberBalanceRequest request, string generatedBy)
    {
        var from = FirstDay;
        var to = Now.Date;
        if (!request.UpToDate)
        {
            if (CheckPeriod(request.FromDate, request.ToDate) is { } error)
            {
                return Result<SalesReportPage>.Fail(error);
            }
            from = request.FromDate!.Value.Date;
            to = request.ToDate!.Value.Date;
        }

        var status = OrAll(request.Status);
        if (status is not (All or MemberBalanceRequest.Active or MemberBalanceRequest.Inactive))
        {
            return Result<SalesReportPage>.Fail("Choose the status.");
        }
        var type = OrAll(request.Type);
        if (type is not (All or MemberBalanceRequest.Debit or MemberBalanceRequest.Credit))
        {
            return Result<SalesReportPage>.Fail("Choose the balance type.");
        }

        var filter = new MemberBalanceFilter(request.WithSales, from, to, OrAll(request.MemberId), request.CardNo?.Trim() ?? string.Empty,
            OrAll(request.Category), status, type);
        return await PageAsync($"MemberBalance|{filter}", request, () => BuildMemberBalanceAsync(filter), generatedBy);
    }

    // CRMemberBalance; CRMemberBalance2 has the sales amount too.
    private async Task<SalesReportTable> BuildMemberBalanceAsync(MemberBalanceFilter filter)
    {
        var fields = new List<SalesReportField<MemberBalanceRow>>
        {
            new("Card No", Text, r => r.CardNo),
            new("Membership No", Text, r => r.MembershipNO),
            new("Name", Text, r => r.CusName),
            new("Email", Text, r => r.Email),
            new("Phone", Text, r => r.Phone),
            new("Balance", Money, r => r.Balance, r => r.Balance)
        };
        if (filter.WithSales)
        {
            fields.Insert(fields.Count - 1, new("Sales Amount", Money, r => r.SalesAmount, r => r.SalesAmount));
        }
        return new SalesReportTable<MemberBalanceRow>(await _reports.GetMemberBalancesAsync(filter), fields)
        {
            Title = filter.WithSales ? "Member Balance Report with Sales" : "Member Balance Report",
            GeneratedAt = Now
        };
    }

    // ---------- Merged Invoice Print ----------

    public async Task<Result<List<MergeableInvoice>>> GetUnpaidInvoicesAsync(string? cardNo, DateTime? from, DateTime? to)
    {
        cardNo = cardNo?.Trim() ?? string.Empty;
        if (cardNo.Length == 0)
        {
            return Result<List<MergeableInvoice>>.Fail("Enter the card or membership no.");
        }
        if (CheckPeriod(from, to) is { } error)
        {
            return Result<List<MergeableInvoice>>.Fail(error);
        }
        return Result<List<MergeableInvoice>>.Success(await _reports.GetUnpaidInvoicesAsync(cardNo, from!.Value, to!.Value));
    }

    public Task<Result<SalesReportPage>> GetMergedInvoiceAsync(MergedInvoiceRequest request, string generatedBy)
    {
        var invoices = request.Invoices.Where(i => !string.IsNullOrWhiteSpace(i)).Select(i => i.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToList();
        return invoices.Count == 0
            ? Task.FromResult(Result<SalesReportPage>.Fail("Choose at least one invoice."))
            : PageAsync($"MergedInvoice|{string.Join('|', invoices)}", request, () => BuildMergedInvoiceAsync(invoices), generatedBy);
    }

    // rptMergedInvoice: per invoice the lines and their total; at the end service charge, VAT and the net total of all.
    private async Task<SalesReportTable> BuildMergedInvoiceAsync(List<string> invoices)
    {
        var rows = await _reports.GetInvoiceLinesAsync(invoices);
        var serviceCharge = rows.Sum(r => r.ServiceCharge + r.ScAmt);
        var vat = rows.Sum(r => r.VAT);
        return new SalesReportTable<MergedInvoiceLine>(rows,
            new SalesReportField<MergedInvoiceLine>[]
            {
                new("Items", Text, r => r.ItemName),
                new("Qty", Quantity, r => r.SQty),
                new("Price", Money, r => r.RPU),
                new("Amount", Money, r => r.TotalAmt, r => r.TotalAmt)
            },
            new[] { new SalesReportGroup<MergedInvoiceLine>(r => r.Invoice, InvoiceHeading, _ => "Invoice Total") })
        {
            Title = "Merged Invoice",
            GeneratedAt = Now,
            Summary =
            {
                new SalesReportSummaryLine { Label = "Service Charge", Amount = serviceCharge },
                new SalesReportSummaryLine { Label = "VAT", Amount = vat },
                new SalesReportSummaryLine { Label = "Net Total", Amount = rows.Sum(r => r.TotalAmt) + serviceCharge + vat }
            }
        };
    }

    private static string InvoiceHeading(MergedInvoiceLine line)
    {
        var parts = new[]
        {
            ("Invoice No", line.Invoice),
            ("Date", line.SaleDT is { } date ? $"{Day(date)}, {date.ToString("h:mm tt", Invariant)}" : string.Empty),
            ("Area", line.Area),
            ("Table", line.TblNo),
            ("Waiter", $"{line.Waiter} {line.WaiterName}"),
            ("Member", line.CusName),
            ("Member No", line.MembershipNO)
        };
        return string.Join(", ", parts.Where(p => p.Item2.Trim().Length > 0).Select(p => $"{p.Item1}: {p.Item2.Trim()}"));
    }

    // ---------- Reconciliation comparison Report ----------

    public Task<List<ReconciliationOption>> GetReconciliationsAsync() => _reports.GetReconciliationsAsync();

    public async Task<Result<SalesReportPage>> GetReconciliationComparisonAsync(ReconciliationComparisonRequest request, string generatedBy)
    {
        var latest = request.LatestNo.Trim();
        var previous = request.PreviousNo.Trim();
        if (string.Equals(latest, previous, StringComparison.OrdinalIgnoreCase))
        {
            return Result<SalesReportPage>.Fail("Choose two different reconciliations.");
        }
        return await PageAsync($"ReconciliationComparison|{latest}|{previous}", request,
            () => BuildReconciliationComparisonAsync(latest, previous), generatedBy);
    }

    // RawMaterialReconciliationReport: what both reconciliations counted, side by side.
    private async Task<SalesReportTable> BuildReconciliationComparisonAsync(string latest, string previous) =>
        new SalesReportTable<ReconciliationComparisonRow>(await _reports.GetReconciliationComparisonAsync(latest, previous),
            new SalesReportField<ReconciliationComparisonRow>[]
            {
                new("ID", Text, r => r.RawMeterialId),
                new("Name", Text, r => r.Name),
                new("Expire Date", Text, r => Expiry(r.ExpireDate)),
                new($"Stock Qty {latest}", Quantity, r => r.LatestStockQty),
                new($"Physical Qty {latest}", Quantity, r => r.LatestPhysicalQty),
                new($"Imbalance Qty {latest}", Quantity, r => r.LatestImbalanceQty),
                new($"Stock Qty {previous}", Quantity, r => r.PreviousStockQty),
                new($"Physical Qty {previous}", Quantity, r => r.PreviousPhysicalQty),
                new($"Imbalance Qty {previous}", Quantity, r => r.PreviousImbalanceQty)
            })
        { Title = "Reconciliation Comparison Report", Landscape = true, GeneratedAt = Now };

    /// <summary>With no-break spaces, so the date stays on one line in its narrow column.</summary>
    private static string Expiry(DateTime? date) =>
        (date is null ? string.Empty : date.Value.Year >= NoExpiryYear ? "No expiry" : Day(date.Value)).Replace(' ', '\u00A0');

    // ---------- QB Log Report ----------

    public async Task<Result<SalesReportPage>> GetQbLogAsync(QbLogRequest request, string generatedBy)
    {
        if (CheckPeriod(request.FromDate, request.ToDate) is { } error)
        {
            return Result<SalesReportPage>.Fail(error);
        }
        var type = OrAll(request.TransactionType);
        if (type != All)
        {
            var known = QbLogRequest.TransactionTypes.FirstOrDefault(t => string.Equals(t, type, StringComparison.OrdinalIgnoreCase));
            if (known is null)
            {
                return Result<SalesReportPage>.Fail("Choose the transaction type.");
            }
            type = known;
        }

        var filter = new QbLogFilter(request.FromDate!.Value.Date, request.ToDate!.Value.Date, type, request.StatusCode);
        return await PageAsync($"QbLog|{request.Summary}|{filter}", request,
            () => request.Summary ? BuildQbLogSummaryAsync(filter) : BuildQbLogDetailsAsync(filter), generatedBy);
    }

    // QBLogReport. It groups by week (Sunday to Saturday) and prints the Sunday as the transaction date; here the heading
    // shows the whole week and each row its own date.
    private async Task<SalesReportTable> BuildQbLogDetailsAsync(QbLogFilter filter) =>
        new SalesReportTable<QbLogRow>(await _reports.GetQbLogAsync(filter, summary: false),
            new SalesReportField<QbLogRow>[]
            {
                new("Date", Date, r => r.TxnDate),
                new("Ref Number", Text, r => r.RefNumber),
                new("Status", Text, r => r.QBStatusMessage),
                new("Credit Account", Text, r => r.CreditAccount),
                new("Credit Amount", Money, r => r.CreditAmount, r => r.CreditAmount),
                new("Debit Account", Text, r => r.DebitAccount),
                new("Debit Amount", Money, r => r.DebitAmount, r => r.DebitAmount),
                new("Created By", Text, r => r.CreateBy),
                new("Created Date", Date, r => r.CreateDate)
            },
            new SalesReportGroup<QbLogRow>[]
            {
                new(r => SortKey(WeekStart(r.TxnDate)), r => $"Transaction Date: {Day(WeekStart(r.TxnDate))} to {Day(WeekStart(r.TxnDate).AddDays(6))}", _ => "Date Total"),
                new(r => SortKey(r.QBStatusCode), r => $"Status Code: {r.QBStatusCode} ({StatusName(r.QBStatusCode)})", _ => "Status Total"),
                new(r => r.JournalType, r => $"Journal Type: {r.JournalType}", _ => "Journal Total")
            })
        { Title = "QuickBooks Data Log Report Details", Landscape = true, GeneratedAt = Now };

    // QBLogReportSummary: a total per date and status, no grand total.
    private async Task<SalesReportTable> BuildQbLogSummaryAsync(QbLogFilter filter) =>
        new SalesReportTable<QbLogRow>(await _reports.GetQbLogAsync(filter, summary: true),
            new SalesReportField<QbLogRow>[]
            {
                new("Date", Date, r => r.TxnDate),
                new("Ref Number", Text, r => r.RefNumber),
                new("Journal Type", Text, r => r.JournalType),
                new("Credit Amount", Money, r => r.CreditAmount, r => r.CreditAmount),
                new("Debit Amount", Money, r => r.DebitAmount, r => r.DebitAmount)
            },
            new SalesReportGroup<QbLogRow>[]
            {
                new(r => $"{SortKey(r.TxnDate)}|{SortKey(r.QBStatusCode)}", r => $"Date: {Day(r.TxnDate)}, Status: {StatusName(r.QBStatusCode)}", _ => "Total")
            })
        { Title = "QuickBooks Data Log Report Summary", GeneratedAt = Now, HasGrandTotal = false };

    /// <summary>The names the legacy summary prints for the QuickBooks status codes.</summary>
    private static string StatusName(int code) => code switch
    {
        0 => "OK",
        3140 => "Invalid Reference",
        3180 => "Imbalance Transaction",
        _ => "Others"
    };

    private static DateTime WeekStart(DateTime date) => date.Date.AddDays(-(int)date.DayOfWeek);

    private static string SortKey(DateTime date) => date.ToString("yyyyMMdd", Invariant);

    /// <summary>Text that sorts like the number, below zero too.</summary>
    private static string SortKey(int number) => ((long)number - int.MinValue).ToString("D10", Invariant);

    // ---------- SMS Log Report ----------

    public Task<List<MemberLedgerEmailMember>> GetMembersAsync() => _members.GetMembersAsync();

    public async Task<Result<SalesReportPage>> GetMessageLogAsync(MessageLogRequest request, string generatedBy)
    {
        if (CheckPeriod(request.FromDate, request.ToDate) is { } error)
        {
            return Result<SalesReportPage>.Fail(error);
        }
        var status = OrAll(request.Status);
        if (status is not (All or MessageLogRequest.Success or MessageLogRequest.Failure))
        {
            return Result<SalesReportPage>.Fail("Choose the status.");
        }

        var filter = new MessageLogFilter(request.Email, request.FromDate!.Value.Date, request.ToDate!.Value.Date, status,
            OrAll(request.MemberId), request.CardNo?.Trim() ?? string.Empty);
        return await PageAsync($"MessageLog|{filter}", request, () => BuildMessageLogAsync(filter), generatedBy);
    }

    // SMSLogReport and EmailLogReport: the same list, with the phone number or the e-mail address.
    private async Task<SalesReportTable> BuildMessageLogAsync(MessageLogFilter filter) =>
        new SalesReportTable<MessageLogRow>(await _reports.GetMessageLogAsync(filter),
            new SalesReportField<MessageLogRow>[]
            {
                new("Member", Text, r => r.MembershipNo),
                new("Name", Text, r => r.CusName),
                new(filter.Email ? "Email" : "Phone", Text, r => r.SentTo),
                new("Sale Date", Date, r => r.SaleDT),
                new("Invoice", Text, r => r.InvoiceNo),
                new("Status", Text, r => ResponseName(r.ResponseStatus)),
                new("Response", Text, r => r.ResponseMessage)
            },
            numbered: true)
        { Title = filter.Email ? "Email Log Report" : "SMS Log Report", Landscape = true, GeneratedAt = Now };

    /// <summary>The words of the status filter for the true or false that is stored.</summary>
    private static string ResponseName(string status) =>
        bool.TryParse(status, out var sent) ? sent ? MessageLogRequest.Success : MessageLogRequest.Failure : status;

    // ---------- Shared ----------

    private Task<Result<SalesReportPage>> PageAsync(string key, ReportPaging paging, Func<Task<SalesReportTable>> build, string generatedBy) =>
        _cache.PageAsync(_header, key, paging.Refresh, build, paging.Page, paging.PageSize, paging.AllPages, generatedBy);

    private static string? CheckPeriod(DateTime? from, DateTime? to)
    {
        if (from is null)
        {
            return "Choose the start date.";
        }
        if (to is null)
        {
            return "Choose the end date.";
        }
        if (from.Value.Year < 1900 || to.Value.Year > 2078) // smalldatetime, the type of SSummary.SaleDT
        {
            return "Choose a valid period.";
        }
        return from.Value.Date > to.Value.Date ? "End date can't be earlier than start date." : null;
    }

    private static string OrAll(string? value) =>
        string.IsNullOrWhiteSpace(value) || string.Equals(value.Trim(), All, StringComparison.OrdinalIgnoreCase) ? All : value.Trim();

    private static string Day(DateTime date) => date.ToString("dd MMM yyyy", Invariant);
}
