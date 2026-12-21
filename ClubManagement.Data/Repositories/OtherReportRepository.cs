using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Queries with the rules of the legacy ones. Member balances: SP_ReportMemberBalance and SP_ReportMemberBalance2 (the
/// second prints no name for a member without a title). Merged invoice: SaleRepositories.SelectInvoiceForMargeInvoice and
/// GetInvoiceList. Comparison: sp_getReconciliationReport, which can only compare the two latest reconciliations. QuickBooks log:
/// QBDataRepositories.GetLogData and GetLogDataSummary. SMS and e-mail log: SMSLogRepositories.SelectAll. Reads only.
/// </summary>
public class OtherReportRepository : IOtherReportRepository
{
    private const int TimeoutSeconds = 120;

    private readonly IDbConnectionFactory _connectionFactory;

    public OtherReportRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    /// <summary>Legacy pads a card number to 5 digits; the number as typed is accepted too.</summary>
    private static string Padded(string cardNo) => cardNo.PadLeft(5, '0');

    public async Task<List<string>> GetMemberCategoriesAsync()
    {
        const string sql = "SELECT DISTINCT CusCategory FROM dbo.Customer WHERE ISNULL(CusCategory, '') <> '' ORDER BY CusCategory;";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<string>(sql)).ToList();
    }

    public async Task<List<MemberBalanceRow>> GetMemberBalancesAsync(MemberBalanceFilter filter)
    {
        // Balance Report lists master members; Balance Report 2 every member with sales in the period.
        var salesColumn = filter.WithSales ? "s.SalesAmount" : "0";
        var title = filter.WithSales ? "ISNULL(c.Title, '') + ' ' + " : string.Empty; // only Balance Report 2 has the title
        var members = filter.WithSales
            ? @"
INNER JOIN (SELECT PrvCusID, CAST(ISNULL(SUM(NetAmt - ReturnedAmt), 0) AS DECIMAL(18, 2)) AS SalesAmount
            FROM dbo.SSummary
            WHERE SaleDT >= @from AND SaleDT < @toExclusive
            GROUP BY PrvCusID) s ON s.PrvCusID = c.PrvCusID
WHERE 1 = 1"
            : @"
WHERE c.IsMasterMember = 1";
        var sql = $@"
SELECT ISNULL(c.CardNo, '') AS CardNo, ISNULL(c.MembershipNO, '') AS MembershipNO,
       LTRIM(RTRIM({title}ISNULL(c.CusName, ''))) AS CusName,
       ISNULL(c.Email, '') AS Email, ISNULL(c.Phone, '') AS Phone, {salesColumn} AS SalesAmount, b.Balance
FROM (SELECT PrvCusID, CAST(ISNULL(SUM(Amount), 0) AS NUMERIC(18, 2)) AS Balance
      FROM dbo.CustomerLedger
      WHERE Dates BETWEEN @from AND @to AND (@MemberId = 'ALL' OR PrvCusID = @MemberId)
      GROUP BY PrvCusID) b
INNER JOIN dbo.Customer c ON c.PrvCusID = b.PrvCusID{members}
  AND (@CardNo = '' OR c.CardNo IN (@CardNo, @padded) OR c.MembershipNO IN (@CardNo, @padded))
  AND (@Category = 'ALL' OR c.CusCategory = @Category)
  AND (@Status = 'ALL' OR (@Status = 'Active' AND c.Active = 'Yes') OR (@Status = 'Inactive' AND c.Active = 'No'))
  AND (@Type = 'ALL' OR (@Type = 'Debit' AND b.Balance < 0) OR (@Type = 'Credit' AND b.Balance > 0))
ORDER BY c.PrvCusID
OPTION (RECOMPILE);";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<MemberBalanceRow>(sql, new
        {
            from = filter.From,
            to = filter.To,
            toExclusive = filter.To.AddDays(1),
            filter.MemberId,
            filter.CardNo,
            padded = Padded(filter.CardNo),
            filter.Category,
            filter.Status,
            filter.Type
        }, commandTimeout: TimeoutSeconds)).ToList();
    }

    public async Task<List<MergeableInvoice>> GetUnpaidInvoicesAsync(string cardNo, DateTime from, DateTime to)
    {
        // Legacy also lists invoices whose lines are all cancelled, but prints nothing for them.
        const string sql = @"
SELECT s.Invoice, s.SaleDT, ISNULL(s.Area, '') AS Area, ISNULL(c.MembershipNO, '') AS MembershipNo,
       LTRIM(RTRIM(ISNULL(c.CusName, ''))) AS CusName, x.NetAmount
FROM dbo.SSummary s
INNER JOIN dbo.Customer c ON c.PrvCusID = s.PrvCusID
CROSS APPLY (SELECT SUM(ISNULL(TotalAmt, 0) + ISNULL(ServiceCharge, 0) + ISNULL(VAT, 0) + ISNULL(ScAmt, 0)) AS NetAmount
             FROM dbo.Sale WHERE Invoice = s.Invoice AND Returned <> 'Y') x
WHERE LEFT(s.Invoice, 2) <> 'CR' AND s.isMemberPaid = 0
  AND s.SaleDT >= @from AND s.SaleDT < @toExclusive
  AND (c.CardNo IN (@cardNo, @padded) OR c.MembershipNO IN (@cardNo, @padded))
  AND x.NetAmount IS NOT NULL
ORDER BY s.SaleDT, s.Invoice;";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<MergeableInvoice>(sql,
            new { cardNo, padded = Padded(cardNo), from = from.Date, toExclusive = to.Date.AddDays(1) }, commandTimeout: TimeoutSeconds)).ToList();
    }

    public async Task<List<MergedInvoiceLine>> GetInvoiceLinesAsync(IReadOnlyCollection<string> invoices)
    {
        // Drinks (category C7) print the names meant for the invoice.
        const string sql = @"
SELECT s.Invoice, (SELECT TOP 1 SaleDT FROM dbo.SSummary WHERE Invoice = s.Invoice) AS SaleDT,
       ISNULL(s.Area, '') AS Area, ISNULL(s.TblNo, '') AS TblNo, ISNULL(s.Waiter, '') AS Waiter, ISNULL(w.WaiterName, '') AS WaiterName,
       LTRIM(RTRIM(ISNULL(c.CusName, ''))) AS CusName, ISNULL(c.MembershipNO, '') AS MembershipNO,
       CASE WHEN s.CategoryId = 'C7' AND s.OptionsID = '' THEN ISNULL(i.Item_name_invoice, 'N/A')
            WHEN s.CategoryId = 'C7' AND s.OptionsID <> '' THEN ISNULL(o.OptionsNameInvoice, 'N/A')
            ELSE ISNULL(s.ItemName, '') END AS ItemName,
       ISNULL(s.SQty, 0) - ISNULL(s.rQty, 0) AS SQty, ISNULL(s.RPU, 0) AS RPU, ISNULL(s.TotalAmt, 0) AS TotalAmt,
       ISNULL(s.ServiceCharge, 0) AS ServiceCharge, ISNULL(s.ScAmt, 0) AS ScAmt, ISNULL(s.VAT, 0) AS VAT
FROM dbo.Sale s
LEFT JOIN dbo.Customer c ON c.PrvCusID = s.PrvCusID
LEFT JOIN dbo.WaiterSetup w ON w.WaiterID = s.Waiter
LEFT JOIN dbo.Items i ON i.Item_id = s.Item_id
LEFT JOIN dbo.Options o ON o.OptionsID = s.OptionsID
WHERE s.Invoice IN @invoices AND s.Returned <> 'Y'
ORDER BY s.Invoice, s.SalesID;";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<MergedInvoiceLine>(sql, new { invoices }, commandTimeout: TimeoutSeconds)).ToList();
    }

    public async Task<List<ReconciliationOption>> GetReconciliationsAsync()
    {
        const string sql = @"
SELECT StockReconcilationNo AS No, MIN(CreateDate) AS Date, COUNT(*) AS Items
FROM dbo.RawMaterialStockReconsilation
WHERE ISNULL(StockReconcilationNo, '') <> ''
GROUP BY StockReconcilationNo
ORDER BY StockReconcilationNo DESC;";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<ReconciliationOption>(sql)).ToList();
    }

    public async Task<List<ReconciliationComparisonRow>> GetReconciliationComparisonAsync(string latestNo, string previousNo)
    {
        const string sql = @"
SELECT d1.RawMeterialId, ISNULL(r.Name, '') AS Name, d1.ExpireDate,
       ISNULL(d1.StockQty, 0) AS LatestStockQty, ISNULL(d1.PhysicalQty, 0) AS LatestPhysicalQty, ISNULL(d1.ImbalanceQty, 0) AS LatestImbalanceQty,
       ISNULL(d2.StockQty, 0) AS PreviousStockQty, ISNULL(d2.PhysicalQty, 0) AS PreviousPhysicalQty, ISNULL(d2.ImbalanceQty, 0) AS PreviousImbalanceQty
FROM dbo.RawMaterialStockReconsilation d1
INNER JOIN dbo.RawMeterial r ON r.ID = d1.RawMeterialId
INNER JOIN dbo.RawMaterialStockReconsilation d2 ON d2.RawMeterialId = d1.RawMeterialId AND d2.ExpireDate = d1.ExpireDate
WHERE d1.StockReconcilationNo = @latestNo AND d2.StockReconcilationNo = @previousNo
ORDER BY r.Name, d1.ExpireDate;";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<ReconciliationComparisonRow>(sql, new { latestNo, previousNo }, commandTimeout: TimeoutSeconds)).ToList();
    }

    public async Task<List<QbLogRow>> GetQbLogAsync(QbLogFilter filter, bool summary)
    {
        const string where = @"
FROM dbo.QBJournalLineLog
WHERE TxnDate >= @From AND TxnDate < @toExclusive
  AND (@TransactionType = 'ALL' OR JournalType = @TransactionType)
  AND (@StatusCode IS NULL OR QBStatusCode = @StatusCode)";
        const string lines = @"
SELECT ISNULL(RefNumber, '') AS RefNumber, TxnDate, ISNULL(QBStatusCode, 0) AS QBStatusCode, ISNULL(QBStatusMessage, '') AS QBStatusMessage,
       ISNULL(JournalType, '') AS JournalType,
       ISNULL(JournalCreditLine_AccountRef_FullName, '') AS CreditAccount, ISNULL(JournalCreditLine_Amount, 0) AS CreditAmount,
       ISNULL(JournalDebitLine_AccountRef_FullName, '') AS DebitAccount, ISNULL(JournalDebitLine_Amount, 0) AS DebitAmount,
       ISNULL(CreateBy, '') AS CreateBy, CreateDate" + where + @"
ORDER BY TxnDate, Id;";

        // Legacy also splits by CreateBy without printing it: a posting repeated by someone else is a row of its own.
        const string postings = @"
SELECT ISNULL(RefNumber, '') AS RefNumber, TxnDate, ISNULL(QBStatusCode, 0) AS QBStatusCode, ISNULL(JournalType, '') AS JournalType,
       ISNULL(SUM(JournalCreditLine_Amount), 0) AS CreditAmount, ISNULL(SUM(JournalDebitLine_Amount), 0) AS DebitAmount,
       ISNULL(CreateBy, '') AS CreateBy" + where + @"
GROUP BY RefNumber, TxnDate, QBStatusCode, CreateBy, JournalType
ORDER BY TxnDate, QBStatusCode, JournalType, RefNumber, CreateBy;";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<QbLogRow>(summary ? postings : lines,
            new { filter.From, toExclusive = filter.To.AddDays(1), filter.TransactionType, filter.StatusCode },
            commandTimeout: TimeoutSeconds)).ToList();
    }

    public async Task<List<MessageLogRow>> GetMessageLogAsync(MessageLogFilter filter)
    {
        const string sql = @"
SELECT ISNULL(c.MembershipNO, '') AS MembershipNo, LTRIM(RTRIM(ISNULL(c.CusName, ''))) AS CusName,
       ISNULL(CASE WHEN @Email = 1 THEN s.Email ELSE s.Phone END, '') AS SentTo, s.SaleDT, ISNULL(s.InvoiceNo, '') AS InvoiceNo,
       ISNULL(s.ResponseStatus, '') AS ResponseStatus, ISNULL(s.ResponseMessage, '') AS ResponseMessage
FROM dbo.SMSLog s
INNER JOIN dbo.Customer c ON c.PrvCusID = s.PrvCusID
WHERE s.TransactionType = @transactionType AND s.SaleDT >= @From AND s.SaleDT < @toExclusive
  AND (@MemberId = 'ALL' OR s.PrvCusID = @MemberId)
  AND (@responseStatus = 'ALL' OR s.ResponseStatus = @responseStatus)
  AND (@CardNo = '' OR c.CardNo IN (@CardNo, @padded) OR c.MembershipNO IN (@CardNo, @padded))
ORDER BY s.Id
OPTION (RECOMPILE);";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<MessageLogRow>(sql, new
        {
            filter.Email,
            transactionType = filter.Email ? "Email" : "SMS",
            filter.From,
            toExclusive = filter.To.AddDays(1),
            filter.MemberId,
            // The senders store true or false.
            responseStatus = filter.Status switch
            {
                MessageLogRequest.Success => "True",
                MessageLogRequest.Failure => "False",
                _ => MessageLogRequest.All
            },
            filter.CardNo,
            padded = Padded(filter.CardNo)
        }, commandTimeout: TimeoutSeconds)).ToList();
    }
}
