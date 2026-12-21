using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

public class MemberRepository : IMemberRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public MemberRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<MembersResponse> GetMembersAsync()
    {
        const string memberSql = @"
SELECT TOP 500 PrvCusID AS PrvCusId, ISNULL(CusCategory, '') AS CusCategory,
       ISNULL(CusName, '') AS CusName, ISNULL(Phone, '') AS Phone, ISNULL(Email, '') AS Email,
       ISNULL(ClubName, '') AS ClubName, ISNULL(CONVERT(nvarchar(50), CardNo), '') AS CardNo,
       ISNULL(MembershipNO, '') AS MembershipNo, ISNULL(Active, 'NO') AS Active,
       COALESCE(IsMasterMember, 0) AS IsMasterMember, ISNULL(CreditLimit, 0) AS CreditLimit
FROM dbo.Customer
ORDER BY PrvCusID DESC";
        const string categorySql = @"
SELECT Id, ISNULL(Name, '') AS Name
FROM dbo.mem_MemberType
WHERE COALESCE(IsActive, CONVERT(bit, 0)) = 1
ORDER BY Id";
        using var db = _connectionFactory.CreateConnection();
        var members = (await db.QueryAsync<MemberDto>(memberSql)).ToList();
        var categories = (await db.QueryAsync<SetupOptionDto>(categorySql)).ToList();
        return new MembersResponse { Members = members, Categories = categories };
    }

    public async Task<(bool Saved, string Id, string Message)> SaveMemberAsync(SaveMemberRequest request, string userId)
    {
        using var db = _connectionFactory.CreateConnection();
        if (string.IsNullOrWhiteSpace(request.PrvCusId))
        {
            var maxId = await db.ExecuteScalarAsync<string?>(
                "SELECT COALESCE(MAX(PrvCusID), '10000000') FROM dbo.Customer WHERE LEN(PrvCusID) = 8");
            var idNumber = long.TryParse(maxId, out var parsed) ? parsed + 1 : 10000001;
            var id = idNumber.ToString();

            var exists = await db.ExecuteScalarAsync<int>(
                @"SELECT COUNT(1) FROM dbo.Customer WHERE Phone=@Phone OR CardNo=@CardNo",
                new { request.Phone, request.CardNo });
            if (exists > 0)
                return (false, string.Empty, "This mobile / card number already exists.");

            const string insertSql = @"
INSERT INTO dbo.Customer
(PrvCusID, CusCategory, CusName, Phone, Active, CreatedBy, CreatedDate, ClubName, CardNo, PinNo,
 MembershipNO, Email, IsMasterMember, CreditLimit)
VALUES
(@Id, @CusCategory, @CusName, @Phone, @Active, @UserId, GETDATE(), @ClubName, @CardNo, @Pin,
 @MembershipNo, @Email, @IsMasterMember, @CreditLimit)";
            await db.ExecuteAsync(insertSql, new
            {
                Id = id,
                request.CusCategory,
                request.CusName,
                request.Phone,
                request.Active,
                UserId = userId,
                request.ClubName,
                request.CardNo,
                Pin = request.Pin ?? string.Empty,
                request.MembershipNo,
                request.Email,
                request.IsMasterMember,
                request.CreditLimit
            });
            return (true, id, "Member saved successfully.");
        }

        const string updateSql = @"
UPDATE dbo.Customer
SET CusCategory=@CusCategory, CusName=@CusName, Phone=@Phone, Active=@Active,
    ClubName=@ClubName, CardNo=@CardNo, MembershipNO=@MembershipNo, Email=@Email,
    IsMasterMember=@IsMasterMember, CreditLimit=@CreditLimit,
    UpdatedBy=@UserId, UpdatedDate=GETDATE()
WHERE PrvCusID=@PrvCusId;
SELECT @@ROWCOUNT;";
        var affected = await db.ExecuteScalarAsync<int>(updateSql, new
        {
            request.PrvCusId,
            request.CusCategory,
            request.CusName,
            request.Phone,
            request.Active,
            request.ClubName,
            request.CardNo,
            request.MembershipNo,
            request.Email,
            request.IsMasterMember,
            request.CreditLimit,
            UserId = userId
        });
        if (affected == 0)
            return (false, string.Empty, "Member was not found.");

        if (!string.IsNullOrEmpty(request.Pin))
            await db.ExecuteAsync("UPDATE dbo.Customer SET PinNo=@Pin WHERE PrvCusID=@PrvCusId",
                new { Pin = request.Pin, request.PrvCusId });
        return (true, request.PrvCusId, "Member updated successfully.");
    }

    public async Task<MemberLookupDto?> LookupMemberAsync(string cardOrMembershipNo)
    {
        const string sql = @"
SELECT TOP 1 c.PrvCusID AS PrvCusId, ISNULL(c.CusName, '') AS CusName,
       ISNULL(c.CusCategory, '') AS CusCategory, ISNULL(c.Phone, '') AS Phone,
       ISNULL(c.ClubName, '') AS ClubName, ISNULL(CONVERT(nvarchar(50), c.CardNo), '') AS CardNo,
       ISNULL(c.MembershipNO, '') AS MembershipNo,
       ISNULL((SELECT SUM(Amount) FROM dbo.CustomerLedger l WHERE l.PrvCusID=c.PrvCusID), 0) AS Balance
FROM dbo.Customer c
WHERE (c.CardNo=@Card OR c.MembershipNO=@Card)
  AND c.Active='YES'
  AND (@Today < ISNULL(c.ExpireDate, @Tomorrow))";
        using var db = _connectionFactory.CreateConnection();
        var today = DateTime.Today;
        return await db.QueryFirstOrDefaultAsync<MemberLookupDto>(sql,
            new { Card = cardOrMembershipNo, Today = today, Tomorrow = today.AddDays(1) });
    }

    public async Task<List<SetupOptionDto>> GetPaymentTypesAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<SetupOptionDto>(
            "SELECT PaymentTypeID AS Id, ISNULL(Name, '') AS Name FROM dbo.PaymentTypeManagement ORDER BY PaymentTypeID")).ToList();
    }

    public async Task<(bool Saved, string TopupId, string Message)> TopupAsync(MemberTopupRequest request, string userId)
    {
        using var db = _connectionFactory.CreateConnection();
        var member = await LookupMemberAsync(request.CardOrMembershipNo);
        if (member == null)
            return (false, string.Empty, "Active member not found.");

        var masterId = await db.ExecuteScalarAsync<string?>(@"
SELECT TOP 1 PrvCusID FROM dbo.Customer
WHERE MembershipNO=(SELECT MembershipNO FROM dbo.Customer WHERE PrvCusID=@MemberId)
  AND COALESCE(IsMasterMember,0)=1
  AND Active='YES'", new { MemberId = member.PrvCusId });
        var ledgerId = masterId ?? member.PrvCusId;

        var max = await db.ExecuteScalarAsync<string?>(
            "SELECT MAX(TOPUPID) FROM dbo.CustomerLedger WHERE TOPUPID LIKE 'T%'");
        var next = 1;
        if (!string.IsNullOrEmpty(max) && int.TryParse(max.Substring(1), out var parsed))
            next = parsed + 1;
        var topupId = "T" + next.ToString("D7");

        const string sql = @"
INSERT INTO dbo.CustomerLedger
(PrvCusID, Amount, Dates, UpdateBy, UpdateDate, TOPUPID, DatesTime, PayType,
 BankCreditCardName, ChequeCardNo, Description, Notes, ServiceChargeAmount,
 TransactionType, TransactionFrom)
VALUES
(@LedgerId, @Amount, @Today, @UserId, @Today, @TopupId, @Now, @PayType,
 @BankCardName, @ChequeCardNo, @Description, @Notes, 0, 'TOPUP', 'WebApp')";
        await db.ExecuteAsync(sql, new
        {
            LedgerId = ledgerId,
            request.Amount,
            Today = DateTime.Today,
            UserId = userId,
            TopupId = topupId,
            Now = DateTime.Now,
            request.PayType,
            BankCardName = request.BankCardName ?? string.Empty,
            ChequeCardNo = request.ChequeCardNo ?? string.Empty,
            Description = "TOP UP By :" + request.CardOrMembershipNo,
            request.Notes
        });
        return (true, topupId, "Topup saved successfully.");
    }

    public async Task<List<MemberTopupDto>> GetTopupsAsync(string? memberId, string? cardOrMembershipNo, DateTime from, DateTime to)
    {
        const string sql = @"
SELECT l.TOPUPID AS TopupId, l.PrvCusID AS MemberId, ISNULL(c.CusName, '') AS MemberName,
       ISNULL(l.Amount, 0) AS Amount, ISNULL(l.Dates, l.DatesTime) AS Date,
       ISNULL(l.PayType, '') AS PayType, ISNULL(l.BankCreditCardName, '') AS BankCardName,
       ISNULL(l.ChequeCardNo, '') AS ChequeCardNo
FROM dbo.CustomerLedger l
LEFT JOIN dbo.Customer c ON c.PrvCusID=l.PrvCusID
WHERE l.TOPUPID IS NOT NULL AND l.TOPUPID <> ''
  AND (@MemberId='' OR l.PrvCusID=@MemberId)
  AND (@Card='' OR c.CardNo=@Card OR c.MembershipNO=@Card)
  AND l.Dates BETWEEN @From AND @To
ORDER BY l.Dates DESC, l.TOPUPID DESC";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<MemberTopupDto>(sql, new
        {
            MemberId = memberId ?? string.Empty,
            Card = cardOrMembershipNo ?? string.Empty,
            From = from.Date,
            To = to.Date
        })).ToList();
    }

    public async Task<(bool Saved, string Message)> UpdateTopupPayTypeAsync(MemberTopupPayTypeRequest request)
    {
        const string sql = @"
UPDATE dbo.CustomerLedger
SET PayType=@PayType,
    BankCreditCardName=@BankCardName,
    ChequeCardNo=@ChequeCardNo
WHERE TOPUPID=@TopupId;
SELECT @@ROWCOUNT;";
        using var db = _connectionFactory.CreateConnection();
        var affected = await db.ExecuteScalarAsync<int>(sql, new
        {
            request.TopupId,
            request.PayType,
            BankCardName = request.BankCardName ?? string.Empty,
            ChequeCardNo = request.ChequeCardNo ?? string.Empty
        });
        return affected > 0
            ? (true, "Topup payment type updated successfully.")
            : (false, "Topup was not found.");
    }

    public async Task<(bool Saved, string Message)> ChangePinAsync(string cardNo, string currentPinHash, string newPinHash)
    {
        using var db = _connectionFactory.CreateConnection();
        var valid = await db.ExecuteScalarAsync<int>(@"
SELECT COUNT(1) FROM dbo.Customer
WHERE CardNo=@Card AND PinNo=@CurrentPin AND Active='YES'
  AND (ExpireDate IS NULL OR GETDATE() < ExpireDate)",
            new { Card = cardNo, CurrentPin = currentPinHash });
        if (valid == 0)
            return (false, "Current PIN is invalid.");

        var affected = await db.ExecuteAsync(
            "UPDATE dbo.Customer SET PinNo=@NewPin WHERE CardNo=@Card",
            new { Card = cardNo, NewPin = newPinHash });
        return affected > 0
            ? (true, "PIN updated successfully.")
            : (false, "Member was not found.");
    }
}
