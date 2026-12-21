using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>Legacy CreditCardManagement: CreditCardList (slno identity).</summary>
public class CreditCardRepository : ICreditCardRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public CreditCardRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // LoadCarditCardList: Select * From [CreditCardList]
    public async Task<List<CreditCardDto>> GetAllAsync()
    {
        const string sql = @"
SELECT CAST(slno AS int) AS Id, ISNULL(CardName, '') AS Name, ISNULL(BankCommission, 0) AS BankCommission,
       ISNULL(ACC_BankCode, '') AS AccBankCode, ISNULL(CommissionCode, '') AS CommissionCode
FROM   dbo.CreditCardList
ORDER  BY slno";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<CreditCardDto>(sql)).ToList();
    }

    // btnSave_Click (Save). Legacy's INSERT has a syntax error and never ran; the web inserts as intended.
    public async Task<(SetupSaveStatus Status, int Id)> InsertAsync(CreditCardDto card)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF EXISTS (SELECT 1 FROM dbo.CreditCardList WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(CardName)) = @Name)
BEGIN ROLLBACK; SELECT 1 AS Status, 0 AS Id; RETURN; END
INSERT INTO dbo.CreditCardList (CardName, BankCommission, ACC_BankCode, CommissionCode)
VALUES (@Name, @BankCommission, @AccBankCode, @CommissionCode);
DECLARE @NewId int = CAST(SCOPE_IDENTITY() AS int);
COMMIT;
SELECT 0 AS Status, @NewId AS Id;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id)>(sql, card);
        return ((SetupSaveStatus)row.Status, row.Id);
    }

    // btnSave_Click (Update): every field, Where slno = code.
    public async Task<SetupSaveStatus> UpdateAsync(CreditCardDto card)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.CreditCardList WITH (UPDLOCK, HOLDLOCK) WHERE slno = @Id)
BEGIN ROLLBACK; SELECT 2; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.CreditCardList WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(CardName)) = @Name AND slno <> @Id)
BEGIN ROLLBACK; SELECT 1; RETURN; END
UPDATE dbo.CreditCardList
SET    CardName = @Name, BankCommission = @BankCommission, ACC_BankCode = @AccBankCode, CommissionCode = @CommissionCode
WHERE  slno = @Id;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        return (SetupSaveStatus)await db.QuerySingleAsync<int>(sql, card);
    }
}
