using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>Legacy BankManagement: BANKLIST (slno identity). ACC_BankCode is not on the form and is never written.</summary>
public class BankRepository : IBankRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public BankRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // LoadBankList: Select * From [BANKLIST]
    public async Task<List<BankDto>> GetAllAsync()
    {
        const string sql = @"
SELECT CAST(slno AS int) AS Id, ISNULL(BANKNAME, '') AS Name, ISNULL(CommissionCode, '') AS CommissionCode,
       ISNULL(BankCommission, 0) AS BankCommission
FROM   dbo.BANKLIST
ORDER  BY slno";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<BankDto>(sql)).ToList();
    }

    // btnSave_Click (Save). Legacy overwrote its INSERT and saved the name only; the web saves the form's fields.
    public async Task<(SetupSaveStatus Status, int Id)> InsertAsync(BankDto bank)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF EXISTS (SELECT 1 FROM dbo.BANKLIST WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(BANKNAME)) = @Name)
BEGIN ROLLBACK; SELECT 1 AS Status, 0 AS Id; RETURN; END
INSERT INTO dbo.BANKLIST (BANKNAME, BankCommission, CommissionCode) VALUES (@Name, @BankCommission, @CommissionCode);
DECLARE @NewId int = CAST(SCOPE_IDENTITY() AS int);
COMMIT;
SELECT 0 AS Status, @NewId AS Id;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id)>(sql, bank);
        return ((SetupSaveStatus)row.Status, row.Id);
    }

    // btnSave_Click (Update): BANKNAME, BankCommission, CommissionCode Where slno = code.
    public async Task<SetupSaveStatus> UpdateAsync(BankDto bank)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.BANKLIST WITH (UPDLOCK, HOLDLOCK) WHERE slno = @Id)
BEGIN ROLLBACK; SELECT 2; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.BANKLIST WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(BANKNAME)) = @Name AND slno <> @Id)
BEGIN ROLLBACK; SELECT 1; RETURN; END
UPDATE dbo.BANKLIST SET BANKNAME = @Name, BankCommission = @BankCommission, CommissionCode = @CommissionCode WHERE slno = @Id;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        return (SetupSaveStatus)await db.QuerySingleAsync<int>(sql, bank);
    }
}
