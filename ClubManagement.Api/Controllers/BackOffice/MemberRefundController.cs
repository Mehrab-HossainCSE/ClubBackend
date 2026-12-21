using System.ComponentModel.DataAnnotations;
using System.Data;
using ClubManagement.Api.Filters;
using ClubManagement.Business.Helpers;
using ClubManagement.Data;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(46)]
public sealed class MemberRefundController : ApiControllerBase
{
    private readonly IDbConnectionFactory _connections;
    public MemberRefundController(IDbConnectionFactory connections) => _connections = connections;

    [HttpPost]
    public async Task<IActionResult> Save(RefundRequest request)
    {
        var token = request.CardOrMembershipNo.Trim();
        if (token.Length == 0) return BadRequest(Result.Fail("Enter member card or membership number."));
        if (request.Amount <= 0 || request.Amount > 99999999m) return BadRequest(Result.Fail("Refund amount must be greater than zero and within the allowed limit."));
        if (request.Pin.Length is < 4 or > 20 || request.Pin.Any(c => !char.IsAsciiDigit(c))) return BadRequest(Result.Fail("Enter a valid 4 to 20 digit PIN."));

        using var db = _connections.CreateConnection();
        if (db.State != ConnectionState.Open) db.Open();
        using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var member = await db.QuerySingleOrDefaultAsync<(string Id, string MembershipNo)>(@"
SELECT TOP (1) PrvCusID AS Id, ISNULL(MembershipNO,'') AS MembershipNo
FROM dbo.Customer WITH (UPDLOCK, HOLDLOCK)
WHERE (CardNo=@Token OR MembershipNO=@Token) AND COALESCE(IsMasterMember,0)=1
  AND Active='YES' AND (ExpireDate IS NULL OR GETDATE()<ExpireDate)", new { Token = token }, tx);
            if (string.IsNullOrEmpty(member.Id)) { tx.Rollback(); return BadRequest(Result.Fail("Active master member not found.")); }

            var validPin = await db.ExecuteScalarAsync<int>(@"SELECT COUNT(1) FROM dbo.Customer WHERE PrvCusID=@Id AND PinNo=@Pin",
                new { member.Id, Pin = LegacyPasswordHasher.Hash(request.Pin) }, tx);
            if (validPin == 0) { tx.Rollback(); return BadRequest(Result.Fail("PIN is invalid.")); }

            var refundId = await db.ExecuteScalarAsync<string>(@"
DECLARE @n int = ISNULL(MAX(TRY_CONVERT(int, SUBSTRING(RefundId,2,20))),0)+1
FROM dbo.CustomerLedger WITH (UPDLOCK,HOLDLOCK) WHERE RefundId LIKE 'R%';
SELECT 'R'+RIGHT('0000000'+CONVERT(varchar(20),@n),7);", transaction: tx);
            await db.ExecuteAsync(@"
INSERT dbo.CustomerLedger (PrvCusID,Amount,Description,Dates,UpdateBy,UpdateDate,RefundId,DatesTime,PayType,BankCreditCardName,ChequeCardNo,Notes)
VALUES (@Id,-@Amount,@Description,GETDATE(),@UserId,GETDATE(),@RefundId,GETDATE(),@PayType,'','',@Notes)",
                new { member.Id, request.Amount, Description = "Refund By :" + token, UserId = CurrentUserId, RefundId = refundId,
                    PayType = "CASH", Notes = request.Notes?.Trim() ?? string.Empty }, tx);
            tx.Commit();
            return Ok(new { succeeded = true, message = "Refund recorded successfully.", refundId });
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }
}

public sealed class RefundRequest
{
    [Required, MaxLength(50)] public string CardOrMembershipNo { get; set; } = string.Empty;
    [Range(typeof(decimal), "0.01", "99999999")] public decimal Amount { get; set; }
    [Required, MinLength(4), MaxLength(20)] public string Pin { get; set; } = string.Empty;
    [MaxLength(250)] public string? Notes { get; set; }
}
