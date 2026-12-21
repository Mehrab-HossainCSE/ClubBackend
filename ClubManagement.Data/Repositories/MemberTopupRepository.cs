using System.Data;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Member Topup: legacy frmCustomerTopUp queries, SP_CustomerCurrentBalance, SaleRepositories.GetUnpaidInvoiceList,
/// GlobalFunction.GetMaxId("TOPUPID", "7", "0000001", "CustomerLedger", "T") and SP_ReportTopupInvoice.
/// </summary>
public class MemberTopupRepository : IMemberTopupRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public MemberTopupRepository(IDbConnectionFactory connectionFactory) => _connectionFactory = connectionFactory;

    public async Task<List<string>> GetPaymentTypesAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<string>(
            "SELECT ISNULL(Name, '') FROM dbo.PaymentTypeManagement WHERE ISNULL(Name, '') <> '' ORDER BY PaymentTypeID")).ToList();
    }

    public async Task<List<string>> GetCardNamesAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<string>(
            "SELECT CardName FROM dbo.CreditCardList WHERE ISNULL(CardName, '') <> '' ORDER BY slno")).ToList();
    }

    public async Task<List<string>> GetBankNamesAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<string>(
            "SELECT BANKNAME FROM dbo.BANKLIST WHERE ISNULL(BANKNAME, '') <> '' ORDER BY slno")).ToList();
    }

    private const string MemberColumns = @"
       c.PrvCusID AS PrvCusId, ISNULL(c.CusName, '') AS CusName, ISNULL(c.CusCategory, '') AS CusCategory,
       ISNULL(c.ClubName, '') AS ClubName, ISNULL(c.CardNo, '') AS CardNo, ISNULL(c.MembershipNO, '') AS MembershipNo,
       ISNULL(c.Phone, '') AS Phone, CAST(CASE WHEN c.Active = 'YES' THEN 1 ELSE 0 END AS bit) AS IsActive";

    // Legacy: (CardNo = @no OR MembershipNO = @no) AND today < ISNULL(ExpireDate, tomorrow).
    public async Task<List<TopupMemberMatchDto>> FindMembersAsync(string cardOrMembershipNo, DateTime today)
    {
        var sql = $@"
SELECT TOP 50 {MemberColumns}
FROM dbo.Customer c
WHERE (c.CardNo = @No OR c.MembershipNO = @No)
  AND @Today < ISNULL(c.ExpireDate, @Tomorrow)
ORDER BY COALESCE(c.IsMasterMember, 0) DESC, c.PrvCusID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<TopupMemberMatchDto>(sql,
            new { No = cardOrMembershipNo, Today = today.Date, Tomorrow = today.Date.AddDays(1) })).ToList();
    }

    public async Task<(TopupMemberDetailDto? Member, byte[]? Photo)> GetMemberAsync(string prvCusId, DateTime today)
    {
        // Legacy LEFT JOINed mem_Files (MemberId int = PrvCusID); compared as text here so a non-numeric id never fails,
        // and one picture is taken where a member has several files.
        var sql = $@"
SELECT {MemberColumns}, p.MemImage AS PhotoBytes
FROM dbo.Customer c
OUTER APPLY (SELECT TOP 1 m.MemImage FROM dbo.mem_Files m
             WHERE CAST(m.MemberId AS nvarchar(20)) = c.PrvCusID AND m.MemImage IS NOT NULL
             ORDER BY m.Id DESC) p
WHERE c.PrvCusID = @Id
  AND @Today < ISNULL(c.ExpireDate, @Tomorrow)";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QueryFirstOrDefaultAsync<MemberRow>(sql,
            new { Id = prvCusId, Today = today.Date, Tomorrow = today.Date.AddDays(1) });
        if (row == null)
            return (null, null);

        var member = new TopupMemberDetailDto
        {
            PrvCusId = row.PrvCusId,
            CusName = row.CusName,
            CusCategory = row.CusCategory,
            ClubName = row.ClubName,
            CardNo = row.CardNo,
            MembershipNo = row.MembershipNo,
            Phone = row.Phone,
            IsActive = row.IsActive,
            Balance = await db.ExecuteScalarAsync<decimal?>("dbo.SP_CustomerCurrentBalance",
                new { PrvCustId = prvCusId }, commandType: CommandType.StoredProcedure) ?? 0m,
        };
        return (member, row.PhotoBytes);
    }

    private sealed class MemberRow : TopupMemberMatchDto
    {
        public byte[]? PhotoBytes { get; set; }
    }

    // SaleRepositories.GetUnpaidInvoiceList, unchanged but for the parameter.
    public async Task<List<TopupUnpaidInvoiceDto>> GetUnpaidInvoicesAsync(string membershipNo)
    {
        const string sql = @"
WITH Sale AS (
    SELECT DISTINCT Invoice, NetAmt, SaleDT, Area FROM dbo.SSummary
    INNER JOIN dbo.Customer c ON c.PrvCusID = dbo.SSummary.PrvCusID
    WHERE IsMemberPaid = 0
      AND c.MembershipNo = @MembershipNo AND LEFT(Invoice, 2) <> 'CR'),
SaleReturn AS (
    SELECT DISTINCT cInvoice AS Invoice, ReturnedAmt, SaleDT, Area FROM dbo.SSummary
    INNER JOIN dbo.Customer c ON c.PrvCusID = dbo.SSummary.PrvCusID
    WHERE IsMemberPaid = 0
      AND c.MembershipNo = @MembershipNo AND LEFT(Invoice, 2) = 'CR')
SELECT Sale.Invoice, ISNULL(Sale.Area, '') AS Area,
       ISNULL(Sale.NetAmt, 0) - ISNULL(SaleReturn.ReturnedAmt, 0) AS NetAmt,
       Sale.SaleDT
FROM Sale
LEFT JOIN SaleReturn ON Sale.Invoice = SaleReturn.Invoice
ORDER BY Sale.SaleDT DESC";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<TopupUnpaidInvoiceDto>(sql, new { MembershipNo = membershipNo }, commandTimeout: 120)).ToList();
    }

    public async Task<string?> GetMasterMemberIdAsync(string membershipNo, DateTime today)
    {
        const string sql = @"
SELECT TOP 1 PrvCusID FROM dbo.Customer
WHERE MembershipNO = @MembershipNo AND IsMasterMember = 1
  AND @Today < ISNULL(ExpireDate, @Tomorrow)
ORDER BY PrvCusID";
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<string?>(sql,
            new { MembershipNo = membershipNo, Today = today.Date, Tomorrow = today.Date.AddDays(1) });
    }

    public async Task<string> SaveTopupAsync(string masterId, string description, SaveMemberTopupRequest request,
        string bankCardName, string chequeCardNo, string userId, DateTime now)
    {
        using var db = _connectionFactory.CreateConnection();
        db.Open();
        using var tx = db.BeginTransaction();

        // One topup number at a time: two cashiers saving together must not get the same TOPUPID.
        await db.ExecuteAsync(
            "EXEC sp_getapplock @Resource = 'CustomerLedger.TOPUPID', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 30000",
            transaction: tx);
        var next = await db.ExecuteScalarAsync<long>(
            "SELECT ISNULL(MAX(RIGHT(TOPUPID, 7)) + 1, 1) FROM dbo.CustomerLedger", transaction: tx);
        var topupId = "T" + next.ToString("0000000");

        const string insertSql = @"
INSERT INTO dbo.CustomerLedger
    (PrvCusID, Amount, Dates, UpdateBy, UpdateDate, TOPUPID, DatesTime, PayType, BankCreditCardName, ChequeCardNo,
     Description, Notes, ServiceChargeAmount, TransactionType, TransactionFrom)
VALUES
    (@PrvCusId, @Amount, @Today, @UserId, @Today, @TopupId, @Now, @PayType, @BankCardName, @ChequeCardNo,
     @Description, @Notes, 0, 'TOPUP', 'WebApp')";
        await db.ExecuteAsync(insertSql, new
        {
            PrvCusId = masterId,
            request.Amount,
            Today = now.Date,
            UserId = userId,
            TopupId = topupId,
            Now = now,
            request.PayType,
            BankCardName = bankCardName,
            ChequeCardNo = chequeCardNo,
            Description = description,
            Notes = request.Notes ?? string.Empty,
        }, tx);

        foreach (var invoice in request.Invoices)
        {
            await db.ExecuteAsync("UPDATE dbo.SSummary SET isMemberPaid = 1 WHERE Invoice = @Invoice OR cInvoice = @Invoice",
                new { Invoice = invoice }, tx, commandTimeout: 120);
        }

        tx.Commit();
        return topupId;
    }

    public async Task<TopupReceiptDto?> GetReceiptAsync(string topupId)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.QueryFirstOrDefaultAsync<TopupReceiptDto>("dbo.SP_ReportTopupInvoice",
            new { CustomerID = "ALL", TOPUPID = topupId }, commandType: CommandType.StoredProcedure);
    }

    public async Task<TopupNotificationDto?> GetNotificationAsync(string topupId)
    {
        const string sql = @"
SELECT c.PrvCusID AS PrvCusId, ISNULL(c.MembershipNo, '') AS MembershipNo, ISNULL(c.Email, '') AS Email,
       cl.TOPUPID AS TopupId, ISNULL(c.Phone, '') AS Phone, ISNULL(cl.Amount, 0) AS Amount,
       ISNULL(dbo.fn_CustomerCurrentBalance(c.PrvCusID), 0) AS CurrentBalance, cl.Dates AS TopUpDate
FROM dbo.CustomerLedger cl
INNER JOIN dbo.Customer c ON cl.PrvCusID = c.PrvCusID
WHERE cl.TOPUPID = @TopupId";
        using var db = _connectionFactory.CreateConnection();
        return await db.QueryFirstOrDefaultAsync<TopupNotificationDto>(sql, new { TopupId = topupId });
    }

    public async Task InsertSmsLogAsync(TopupNotificationDto? details, string topupId, string messageBody,
        string responseStatus, string responseMessage, string transactionType)
    {
        // Legacy wrote a log row only when the topup details were found.
        if (details == null)
            return;
        const string sql = @"
INSERT INTO dbo.SMSLog (PrvCusID, SaleDT, Email, Phone, NetAmt, CurrentBalance, MessageBody, SendTime,
                        ResponseStatus, ResponseMessage, InvoiceNo, TransactionType)
VALUES (@PrvCusId, @SaleDT, @Email, @Phone, @NetAmt, @CurrentBalance, @MessageBody, GETDATE(),
        @ResponseStatus, @ResponseMessage, @InvoiceNo, @TransactionType)";
        using var db = _connectionFactory.CreateConnection();
        await db.ExecuteAsync(sql, new
        {
            details.PrvCusId,
            SaleDT = details.TopUpDate,
            details.Email,
            details.Phone,
            NetAmt = details.Amount,
            details.CurrentBalance,
            MessageBody = messageBody.Length > 500 ? messageBody[..500] : messageBody,
            ResponseStatus = responseStatus,
            ResponseMessage = responseMessage,
            InvoiceNo = topupId,
            TransactionType = transactionType,
        });
    }
}
