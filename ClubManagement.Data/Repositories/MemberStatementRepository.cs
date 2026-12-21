using System.Data;
using System.Globalization;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Member Contribution Report: the legacy procedure. Email Member Ledger: queries that return the same rows as
/// SP_ReportCustomerLedger (it adds the balance up with a cursor: 40 s for a long ledger) and
/// SP_GetSalesDetailsMemberReportEmail (up to 12 s a month, and it fails for names over 50 characters). Reads only.
/// </summary>
public class MemberStatementRepository : IMemberStatementRepository
{
    private const int TimeoutSeconds = 120;

    private readonly IDbConnectionFactory _connectionFactory;

    public MemberStatementRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<List<MemberContributionRow>> GetContributionsAsync(int year, int month)
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<MemberContributionRow>("dbo.SP_Report_CusotmerContribution",
            new
            {
                Year = year.ToString(CultureInfo.InvariantCulture),
                Month = month.ToString(CultureInfo.InvariantCulture),
                CusMemberShipNo = string.Empty // not used by the procedure; legacy passed ""
            },
            commandType: CommandType.StoredProcedure, commandTimeout: TimeoutSeconds)).ToList();
    }

    public async Task<List<MemberLedgerEmailMember>> GetMembersAsync()
    {
        const string sql = @"
SELECT RTRIM(PrvCusID) AS PrvCusId, LTRIM(RTRIM(ISNULL(CusName, ''))) AS CusName,
       ISNULL(MembershipNO, '') AS MembershipNo, ISNULL(CardNo, '') AS CardNo
FROM dbo.Customer
WHERE IsMasterMember = 1 AND ISNULL(PrvCusID, '') <> ''
ORDER BY CASE WHEN ISNULL(CusName, '') = '' THEN 1 ELSE 0 END, CusName, MembershipNO;";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<MemberLedgerEmailMember>(sql)).ToList();
    }

    public async Task<MemberStatementMember?> GetMemberAsync(string memberId)
    {
        const string sql = @"
SELECT TOP 1 RTRIM(PrvCusID) AS PrvCusID, LTRIM(RTRIM(ISNULL(CusName, ''))) AS CusName, ISNULL(CardNo, '') AS CardNo,
       ISNULL(MembershipNO, '') AS MembershipNO, ISNULL(Phone, '') AS Phone, ISNULL(Email, '') AS Email, ISNULL(Active, '') AS Active
FROM dbo.Customer
WHERE PrvCusID = @memberId AND IsMasterMember = 1;";
        using var db = _connectionFactory.CreateConnection();
        return await db.QueryFirstOrDefaultAsync<MemberStatementMember>(sql, new { memberId });
    }

    public async Task<MemberLedger> GetLedgerAsync(string memberId, DateTime from, DateTime to)
    {
        const string sql = @"
SELECT CAST(ISNULL(SUM(Amount), 0) AS NUMERIC(18, 2)) FROM dbo.CustomerLedger WHERE PrvCusID = @memberId AND Dates < @from;
SELECT Dates, ISNULL(Description, '') AS Description, ISNULL(Notes, '') AS Notes, ISNULL(PayType, '') AS PayType,
       ISNULL(BankCreditCardName, '') AS BankCreditCardName, CAST(ISNULL(Amount, 0) AS NUMERIC(18, 2)) AS Amount
FROM dbo.CustomerLedger
WHERE PrvCusID = @memberId AND Dates BETWEEN @from AND @to
ORDER BY CustomerLedgerID;";
        using var db = _connectionFactory.CreateConnection();
        using var grid = await db.QueryMultipleAsync(sql, new { memberId, from = from.Date, to = to.Date }, commandTimeout: TimeoutSeconds);
        return new MemberLedger
        {
            Opening = await grid.ReadSingleAsync<decimal>(),
            Entries = (await grid.ReadAsync<MemberLedgerEntry>()).ToList()
        };
    }

    // The procedure takes every customer with the same membership number: the member and the family. Another master
    // member who happens to have the same number is left out here, so one member's invoices are never mailed to another.
    public async Task<List<MemberInvoiceLine>> GetInvoiceLinesAsync(string memberId, DateTime from, DateTime to)
    {
        const string sql = @"
SET NOCOUNT ON;
DECLARE @No NVARCHAR(255) = (SELECT TOP 1 MembershipNO FROM dbo.Customer WHERE PrvCusID = @memberId);

SELECT PrvCusID, MAX(ISNULL(CusName, '')) AS CusName, MAX(ISNULL(CardNo, '')) AS CardNo, MAX(ISNULL(MembershipNO, '')) AS MembershipNo
INTO #m
FROM dbo.Customer
WHERE PrvCusID = @memberId OR (MembershipNO = @No AND @No <> '' AND ISNULL(IsMasterMember, 0) = 0)
GROUP BY PrvCusID;

SELECT s.SalesID, s.Invoice, s.SaleDT, s.Item_id, s.ItemName, s.RPU + s.DiscAmtPrd AS RPU, s.SQty, ISNULL(s.rQty, 0) AS rQty,
       s.VAT, s.DiscAmtPrd, s.ScAmt, s.OptionsID, s.AddonsID, m.PrvCusID, m.CusName, m.CardNo, m.MembershipNo
INTO #s
FROM dbo.Sale s
INNER JOIN #m m ON m.PrvCusID = s.PrvCusID
WHERE s.SaleDT BETWEEN @from AND @to;

-- Items that are sold through options: the option line has the quantity, the item and add-on lines print 0.
SELECT i.Item_id
INTO #o
FROM (SELECT DISTINCT Item_id FROM #s WHERE OptionsID = '') i
WHERE EXISTS (SELECT 1 FROM dbo.Sale o WHERE o.Item_id = i.Item_id AND o.OptionsID <> '' AND o.AddonsID = '');

SELECT x.PrvCusID AS PrvCustId, x.CusName AS CustomerName, x.CardNo, x.MembershipNo, ISNULL(x.Invoice, '') AS Invoice, x.SaleDT,
       ISNULL(x.ItemName, '') AS ItemName, ISNULL(x.RPU, 0) AS RPU, ISNULL(x.SQty, 0) AS SQty, ISNULL(x.SQty2, 0) AS SQty2,
       ISNULL(x.VatAmt, 0) AS VatAmt, ISNULL(x.DiscAmt, 0) AS DiscAmt, ISNULL(x.SrvChrg, 0) AS SrvChrg
FROM (
    SELECT s.SalesID, 0 AS Cancelled, s.PrvCusID, s.CusName, s.CardNo, s.MembershipNo, s.Invoice, s.SaleDT, s.ItemName, s.RPU, s.SQty,
           CASE WHEN o.Item_id IS NOT NULL AND s.OptionsID = '' THEN 0 ELSE s.SQty END AS SQty2,
           s.VAT AS VatAmt, s.DiscAmtPrd * s.SQty AS DiscAmt, s.ScAmt AS SrvChrg
    FROM #s s
    LEFT JOIN #o o ON o.Item_id = s.Item_id
    UNION ALL
    SELECT s.SalesID, 1, s.PrvCusID, s.CusName, s.CardNo, s.MembershipNo, c.Invoice, s.SaleDT, s.ItemName, s.RPU, -s.rQty,
           CASE WHEN o.Item_id IS NOT NULL AND s.OptionsID = '' THEN 0 ELSE -s.rQty END,
           s.VAT, s.DiscAmtPrd * s.rQty, CASE WHEN s.SQty = 0 THEN 0 ELSE s.ScAmt / s.SQty * s.rQty END
    FROM #s s
    LEFT JOIN #o o ON o.Item_id = s.Item_id
    OUTER APPLY (SELECT TOP 1 v.Invoice FROM dbo.SSummary v WHERE v.cInvoice = s.Invoice) c
    WHERE s.rQty > 0
) x
ORDER BY x.SalesID, x.Cancelled;";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<MemberInvoiceLine>(sql, new { memberId, from = from.Date, to = to.Date }, commandTimeout: TimeoutSeconds)).ToList();
    }
}
