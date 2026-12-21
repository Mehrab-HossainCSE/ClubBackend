using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy CLWaiterSetup: WaiterSetup (WaiterID nvarchar(4), name, address, phone, Y/N flags, login name, password).
/// 9999 is the default "N/A" waiter that sales fall back to; it is never deleted and never counted for new ids.
/// </summary>
public class WaiterRepository : IWaiterRepository
{
    /// <summary>What refers to a waiter id (both keep it as text).</summary>
    private static readonly TableReference[] References =
    {
        new("SSummary", "WaiterID", "bills", IsText: true),
        new("Sale", "Waiter", "sale lines", IsText: true),
    };

    private readonly IDbConnectionFactory _connectionFactory;

    public WaiterRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // SelectAll (plus the login name the edit form shows; never the password).
    public async Task<List<WaiterDto>> GetAllAsync()
    {
        const string sql = @"
SELECT WaiterID AS Id,
       ISNULL(WaiterName, '')    AS Name,
       ISNULL(LogInName, '')     AS LogInName,
       ISNULL(WaiterAddress, '') AS Address,
       ISNULL(Phone, '')         AS Phone,
       CAST(CASE WHEN IsActive = 'Y' THEN 1 ELSE 0 END AS bit)            AS IsActive,
       CAST(CASE WHEN IsVoidPermission = 'Y' THEN 1 ELSE 0 END AS bit)    AS IsVoidPermission,
       CAST(CASE WHEN IsReprintPermission = 'Y' THEN 1 ELSE 0 END AS bit) AS IsReprintPermission,
       CAST(CASE WHEN ISNULL([Password], '') <> '' THEN 1 ELSE 0 END AS bit) AS HasPassword
FROM   dbo.WaiterSetup
ORDER  BY WaiterID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<WaiterDto>(sql)).ToList();
    }

    // Save: WaiterID = GetMaxID(): MAX(WaiterID) + 1 other than 9999, four digits, or 0001 for the first.
    // Ids that are not all digits are left out of the count (legacy would stop with an error on them).
    public async Task<(WaiterSaveStatus Status, string Id)> InsertAsync(WaiterDto waiter, string password)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF EXISTS (SELECT 1 FROM dbo.WaiterSetup WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(WaiterName)) = @Name)
BEGIN ROLLBACK; SELECT 1 AS Status, '' AS Id; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.WaiterSetup WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(LogInName)) = @LogInName)
BEGIN ROLLBACK; SELECT 2 AS Status, '' AS Id; RETURN; END

DECLARE @Next int = (
    SELECT ISNULL(MAX(CASE WHEN WaiterID <> '' AND WaiterID NOT LIKE '%[^0-9]%' THEN CAST(WaiterID AS int) END), 0) + 1
    FROM   dbo.WaiterSetup WITH (UPDLOCK, HOLDLOCK)
    WHERE  WaiterID <> '9999');
IF @Next >= 9999
BEGIN ROLLBACK; SELECT 5 AS Status, '' AS Id; RETURN; END

DECLARE @NewId nvarchar(4) = RIGHT('0000' + CAST(@Next AS varchar(10)), 4);
INSERT INTO dbo.WaiterSetup (WaiterID, WaiterName, WaiterAddress, Phone, IsActive, LogInName, [Password], IsVoidPermission, IsReprintPermission)
VALUES (@NewId, @Name, @Address, @Phone, @IsActive, @LogInName, @Password, @IsVoid, @IsReprint);
COMMIT;
SELECT 0 AS Status, @NewId AS Id;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, string Id)>(sql, Parameters(waiter, password));
        return ((WaiterSaveStatus)row.Status, row.Id);
    }

    // Update: every field; the password only when a new one is given.
    public async Task<WaiterSaveStatus> UpdateAsync(WaiterDto waiter, string? password)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
DECLARE @Stored nvarchar(255);
SELECT @Stored = ISNULL([Password], '') FROM dbo.WaiterSetup WITH (UPDLOCK, HOLDLOCK) WHERE WaiterID = @WaiterId;
IF @@ROWCOUNT = 0
BEGIN ROLLBACK; SELECT 3; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.WaiterSetup WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(WaiterName)) = @Name AND WaiterID <> @WaiterId)
BEGIN ROLLBACK; SELECT 1; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.WaiterSetup WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(LogInName)) = @LogInName AND WaiterID <> @WaiterId)
BEGIN ROLLBACK; SELECT 2; RETURN; END
IF @Password IS NULL AND @Stored = ''
BEGIN ROLLBACK; SELECT 4; RETURN; END

UPDATE dbo.WaiterSetup
SET    WaiterName = @Name, WaiterAddress = @Address, Phone = @Phone, IsActive = @IsActive, LogInName = @LogInName,
       [Password] = ISNULL(@Password, [Password]), IsVoidPermission = @IsVoid, IsReprintPermission = @IsReprint
WHERE  WaiterID = @WaiterId;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        return (WaiterSaveStatus)await db.QuerySingleAsync<int>(sql, Parameters(waiter, password));
    }

    public async Task<string?> GetNameAsync(string id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<string?>("SELECT WaiterName FROM dbo.WaiterSetup WHERE WaiterID = @Id", new { Id = id });
    }

    public async Task<List<UsageCount>> GetUsageAsync(string id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await SetupSql.CountReferencesAsync(db, References, id);
    }

    // btnDelete_Click: delete from WaiterSetup where WaiterID = id (never 9999).
    public async Task<bool> DeleteAsync(string id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync("DELETE FROM dbo.WaiterSetup WHERE WaiterID = @Id AND WaiterID <> '9999'", new { Id = id }) > 0;
    }

    private static object Parameters(WaiterDto w, string? password) => new
    {
        WaiterId = w.Id,
        w.Name,
        w.Address,
        w.Phone,
        w.LogInName,
        Password = password,
        IsActive = YesNo(w.IsActive),
        IsVoid = YesNo(w.IsVoidPermission),
        IsReprint = YesNo(w.IsReprintPermission)
    };

    private static string YesNo(bool value) => value ? "Y" : "N";
}
