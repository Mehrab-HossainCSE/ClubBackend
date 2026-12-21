using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>Legacy FrmCounterManagement: CounterList (no delete), with CounterList_log for updates.</summary>
public class CounterRepository : ICounterRepository
{
    // Legacy GetCounterId: (1000 + Max(SL) + 1).ToString().Substring(1), i.e. three digits.
    private const string NextIdSql = "SUBSTRING(CAST(1000 + ISNULL(MAX(SL), 0) + 1 AS varchar(12)), 2, 20)";

    private readonly IDbConnectionFactory _connectionFactory;

    public CounterRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // GetCounterList (in SL order, as entered).
    public async Task<List<CounterDto>> GetAllAsync()
    {
        const string sql = @"
SELECT ISNULL(CounterId, '') AS CounterId, ISNULL(MAC_Address, '') AS MacAddress, InvoicePrintCopy
FROM   dbo.CounterList
ORDER  BY SL, ID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<CounterDto>(sql)).ToList();
    }

    public async Task<string> GetNextCounterIdAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<string>($"SELECT {NextIdSql} FROM dbo.CounterList") ?? "001";
    }

    // Save: legacy inserts SL, CounterId, MAC, copies, the user and today's date.
    public async Task<(CounterSaveStatus Status, string CounterId)> InsertAsync(string macAddress, int copies, string userName)
    {
        var sql = $@"
SET XACT_ABORT ON;
BEGIN TRAN;
DECLARE @SL int, @CounterId nvarchar(20);
SELECT @SL = ISNULL(MAX(SL), 0) + 1, @CounterId = {NextIdSql} FROM dbo.CounterList WITH (UPDLOCK, HOLDLOCK);

IF EXISTS (SELECT 1 FROM dbo.CounterList WITH (UPDLOCK, HOLDLOCK) WHERE MAC_Address = @Mac)
BEGIN ROLLBACK; SELECT 1 AS Status, @CounterId AS CounterId; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.CounterList WHERE CounterId = @CounterId)
BEGIN ROLLBACK; SELECT 2 AS Status, @CounterId AS CounterId; RETURN; END

INSERT INTO dbo.CounterList (SL, CounterId, MAC_Address, InvoicePrintCopy, UserName, UpdatedDate)
VALUES (@SL, @CounterId, @Mac, @Copies, @UserName, CAST(CAST(GETDATE() AS date) AS datetime));
COMMIT;
SELECT 0 AS Status, @CounterId AS CounterId;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, string CounterId)>(sql, new { Mac = macAddress, Copies = copies, UserName = userName });
        return ((CounterSaveStatus)row.Status, row.CounterId);
    }

    // Update: legacy copies the old row to CounterList_log ('Updated') with the user and today's date, then updates.
    public async Task<CounterSaveStatus> UpdateAsync(string counterId, string macAddress, int copies, string userName)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.CounterList WITH (UPDLOCK, HOLDLOCK) WHERE CounterId = @CounterId)
BEGIN ROLLBACK; SELECT 3; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.CounterList WITH (UPDLOCK, HOLDLOCK) WHERE MAC_Address = @Mac AND CounterId <> @CounterId)
BEGIN ROLLBACK; SELECT 1; RETURN; END

DECLARE @Today datetime = CAST(CAST(GETDATE() AS date) AS datetime);
INSERT INTO dbo.CounterList_log (SL, CounterId, MAC_Address, InvoicePrintCopy, UserName, UpdatedDate, ChangeType)
SELECT SL, CounterId, MAC_Address, InvoicePrintCopy, @UserName, @Today, 'Updated'
FROM   dbo.CounterList WHERE CounterId = @CounterId;

UPDATE dbo.CounterList
SET    MAC_Address = @Mac, InvoicePrintCopy = @Copies, UserName = @UserName, UpdatedDate = @Today
WHERE  CounterId = @CounterId;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        var status = await db.QuerySingleAsync<int>(sql, new { CounterId = counterId, Mac = macAddress, Copies = copies, UserName = userName });
        return (CounterSaveStatus)status;
    }
}
