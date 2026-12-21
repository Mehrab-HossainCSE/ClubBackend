using System.Data;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;
using Microsoft.Data.SqlClient;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy UserManagement + UserSMRepositories on UsersSM (PK userid, case-insensitive collation).
/// Insert writes the columns legacy wrote with a value (Userid2 = userid, Allowbackdatesale 'YES', up01 0) plus up02
/// from the form; Password2 (a plain-text copy read only by desktop screens that are no longer reachable) is left NULL.
/// Update writes the legacy columns (username, Designation, isAdminUser, isDeletePermission, KitchenId) and up02.
/// An admin is a user with isAdminUser = 'Y' and up02 = 1; the last one is never demoted, locked out or deleted.
/// </summary>
public class UserSetupRepository : IUserSetupRepository
{
    private const string IsAdminSql = "LTRIM(RTRIM(ISNULL(isAdminUser, ''))) = 'Y' AND ISNULL(up02, 0) = 1";

    private readonly IDbConnectionFactory _connectionFactory;

    public UserSetupRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<List<SetupUserDto>> GetUsersAsync()
    {
        const string sql = @"
SELECT u.userid                                   AS UserId,
       ISNULL(u.username, '')                     AS UserName,
       ISNULL(u.Designation, '')                  AS Designation,
       CASE WHEN u.KitchenId > 0 THEN u.KitchenId END AS KitchenId,
       ISNULL(d.DepartmentName, '')               AS KitchenName,
       CAST(CASE WHEN LTRIM(RTRIM(ISNULL(u.isAdminUser, ''))) = 'Y' THEN 1 ELSE 0 END AS bit)        AS IsAdmin,
       CAST(CASE WHEN LTRIM(RTRIM(ISNULL(u.isDeletePermission, ''))) = 'Y' THEN 1 ELSE 0 END AS bit) AS IsDeletePermission,
       CAST(ISNULL(u.up02, 0) AS bit)             AS HasBackOfficeAccess
FROM   dbo.UsersSM u
LEFT   JOIN dbo.Department d ON d.ID = u.KitchenId AND u.KitchenId > 0
ORDER  BY u.userid";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<SetupUserDto>(sql)).ToList();
    }

    // Legacy LoadKitchen: DepartmentRepository.SelectAll.
    public async Task<List<LookupDto>> GetKitchensAsync()
    {
        const string sql = "SELECT ID AS Id, ISNULL(DepartmentName, '') AS Name FROM dbo.Department ORDER BY DepartmentName";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<LookupDto>(sql)).ToList();
    }

    public async Task<UserSaveStatus> InsertAsync(SetupUserWrite user)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF EXISTS (SELECT 1 FROM dbo.UsersSM WITH (UPDLOCK, HOLDLOCK) WHERE userid = @UserId)
BEGIN ROLLBACK; SELECT 1; RETURN; END
IF @KitchenId > 0 AND NOT EXISTS (SELECT 1 FROM dbo.Department WHERE ID = @KitchenId)
BEGIN ROLLBACK; SELECT 4; RETURN; END

INSERT INTO dbo.UsersSM (userid, Userid2, username, Designation, [Password], Allowbackdatesale,
                         isAdminUser, isDeletePermission, KitchenId, up01, up02)
VALUES (@UserId, @UserId, @UserName, @Designation, @PasswordHash, 'YES',
        @IsAdmin, @IsDelete, @KitchenId, 0, @BackOffice);
COMMIT;
SELECT 0;";
        try
        {
            using var db = _connectionFactory.CreateConnection();
            return (UserSaveStatus)await db.QuerySingleAsync<int>(sql, Parameters(user));
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            // Added by someone else between the check and the insert.
            return UserSaveStatus.UserIdExists;
        }
    }

    public async Task<UserSaveStatus> UpdateAsync(SetupUserWrite user)
    {
        var sql = $@"
SET XACT_ABORT ON;
BEGIN TRAN;
DECLARE @WasAdmin bit;
SELECT @WasAdmin = CASE WHEN {IsAdminSql} THEN 1 ELSE 0 END
FROM   dbo.UsersSM WITH (UPDLOCK, HOLDLOCK) WHERE userid = @UserId;
IF @@ROWCOUNT = 0
BEGIN ROLLBACK; SELECT 2; RETURN; END
IF @KitchenId > 0 AND NOT EXISTS (SELECT 1 FROM dbo.Department WHERE ID = @KitchenId)
BEGIN ROLLBACK; SELECT 4; RETURN; END
IF @WasAdmin = 1 AND NOT (@IsAdmin = 'Y' AND @BackOffice = 1)
   AND NOT EXISTS (SELECT 1 FROM dbo.UsersSM WITH (UPDLOCK, HOLDLOCK) WHERE userid <> @UserId AND {IsAdminSql})
BEGIN ROLLBACK; SELECT 3; RETURN; END

UPDATE dbo.UsersSM
SET    username = @UserName, Designation = @Designation, isAdminUser = @IsAdmin, isDeletePermission = @IsDelete,
       KitchenId = @KitchenId, up02 = @BackOffice
WHERE  userid = @UserId;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        return (UserSaveStatus)await db.QuerySingleAsync<int>(sql, Parameters(user));
    }

    // btnDelete_Click: delete from UsersSM where userid = id.
    public async Task<UserSaveStatus> DeleteAsync(string userId)
    {
        var sql = $@"
SET XACT_ABORT ON;
BEGIN TRAN;
DECLARE @WasAdmin bit;
SELECT @WasAdmin = CASE WHEN {IsAdminSql} THEN 1 ELSE 0 END
FROM   dbo.UsersSM WITH (UPDLOCK, HOLDLOCK) WHERE userid = @UserId;
IF @@ROWCOUNT = 0
BEGIN ROLLBACK; SELECT 2; RETURN; END
IF @WasAdmin = 1 AND NOT EXISTS (SELECT 1 FROM dbo.UsersSM WITH (UPDLOCK, HOLDLOCK) WHERE userid <> @UserId AND {IsAdminSql})
BEGIN ROLLBACK; SELECT 3; RETURN; END

DELETE FROM dbo.UsersSM WHERE userid = @UserId;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        return (UserSaveStatus)await db.QuerySingleAsync<int>(sql, new { UserId = userId });
    }

    private static object Parameters(SetupUserWrite u) => new
    {
        u.UserId,
        u.UserName,
        u.Designation,
        u.PasswordHash,
        u.KitchenId,
        IsAdmin = u.IsAdmin ? "Y" : "N",
        IsDelete = u.IsDeletePermission ? "Y" : "N",
        BackOffice = u.HasBackOfficeAccess
    };
}

/// <summary>Legacy ChangeUserPassword: lists UsersSM users and sets [Password] (the legacy hash) only.</summary>
public class ChangePasswordRepository : IChangePasswordRepository
{
    private const string Columns = "userid AS UserId, ISNULL(username, '') AS UserName, ISNULL(Designation, '') AS Designation";

    private readonly IDbConnectionFactory _connectionFactory;

    public ChangePasswordRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<List<ChangePasswordUserDto>> GetUsersAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<ChangePasswordUserDto>($"SELECT {Columns} FROM dbo.UsersSM ORDER BY userid")).ToList();
    }

    public async Task<ChangePasswordUserDto?> GetUserAsync(string userId)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.QueryFirstOrDefaultAsync<ChangePasswordUserDto>(
            $"SELECT TOP 1 {Columns} FROM dbo.UsersSM WHERE userid = @UserId", new { UserId = userId });
    }

    public async Task<bool> UpdatePasswordAsync(string userId, string passwordHash)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync("UPDATE dbo.UsersSM SET [Password] = @Hash WHERE userid = @UserId",
            new { UserId = userId, Hash = passwordHash }) > 0;
    }
}

/// <summary>
/// Legacy frmConferenceLogClear. Conference holds one row per desktop sign-in (the desktop refuses a second sign-in
/// while one is there); TempSales holds the desktop's open order lines. The web app uses neither.
/// </summary>
public class ConferenceLogRepository : IConferenceLogRepository
{
    /// <summary>sp_IndexRebild rebuilds every index over 50% fragmented; give it time on the live database.</summary>
    private const int IndexRebuildTimeoutSeconds = 30 * 60;

    private readonly IDbConnectionFactory _connectionFactory;

    public ConferenceLogRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<List<ConferenceRow>> GetSessionsAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<ConferenceRow>("SELECT UserID AS UserId, CounterID AS CounterId FROM dbo.Conference")).ToList();
    }

    public async Task<Dictionary<string, int>> GetOpenOrderLinesAsync()
    {
        const string sql = "SELECT ISNULL(UserId, '') AS UserId, COUNT(*) AS Lines FROM dbo.TempSales GROUP BY ISNULL(UserId, '')";
        using var db = _connectionFactory.CreateConnection();
        var rows = await db.QueryAsync<(string UserId, int Lines)>(sql);
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (userId, lines) in rows)
        {
            var key = userId.Trim();
            result[key] = result.GetValueOrDefault(key) + lines;
        }
        return result;
    }

    public async Task<Dictionary<string, string>> GetNamesAsync(IReadOnlyCollection<string> userIds)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (userIds.Count == 0)
            return result;

        const string sql = @"
SELECT userid AS UserId, ISNULL(username, '') AS Name, 0 AS Pref FROM dbo.UsersSM WHERE userid IN @Ids
UNION ALL
SELECT LogInName, ISNULL(WaiterName, ''), 1 FROM dbo.WaiterSetup WHERE LogInName IN @Ids";
        using var db = _connectionFactory.CreateConnection();
        var rows = await db.QueryAsync<(string UserId, string Name, int Pref)>(sql, new { Ids = userIds });
        foreach (var row in rows.OrderBy(r => r.Pref))
        {
            if (!string.IsNullOrWhiteSpace(row.Name))
                result.TryAdd(row.UserId.Trim(), row.Name.Trim());
        }
        return result;
    }

    // dgvList_CellClick: delete from Conference and TempSales where the user id matches.
    public async Task<ConferenceClearResult> ClearUserAsync(string userId)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
DELETE FROM dbo.Conference WHERE UserID = @UserId;
DECLARE @Sessions int = @@ROWCOUNT;
DELETE FROM dbo.TempSales WHERE UserId = @UserId;
DECLARE @Lines int = @@ROWCOUNT;
COMMIT;
SELECT @Sessions AS Sessions, @Lines AS OpenOrderLines;";
        using var db = _connectionFactory.CreateConnection();
        return await db.QuerySingleAsync<ConferenceClearResult>(sql, new { UserId = userId });
    }

    // btnRemove_Click: delete from Conference; delete from TempSales.
    public async Task<ConferenceClearResult> ClearAllAsync()
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
DELETE FROM dbo.Conference;
DECLARE @Sessions int = @@ROWCOUNT;
DELETE FROM dbo.TempSales;
DECLARE @Lines int = @@ROWCOUNT;
COMMIT;
SELECT @Sessions AS Sessions, @Lines AS OpenOrderLines;";
        using var db = _connectionFactory.CreateConnection();
        return await db.QuerySingleAsync<ConferenceClearResult>(sql);
    }

    // btnIndexing_Click: EXEC sp_IndexRebild.
    public async Task<bool> RebuildIndexesAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        if (await db.ExecuteScalarAsync<int?>("SELECT OBJECT_ID('dbo.sp_IndexRebild', 'P')") is null)
            return false;
        await db.ExecuteAsync("dbo.sp_IndexRebild", commandType: CommandType.StoredProcedure, commandTimeout: IndexRebuildTimeoutSeconds);
        return true;
    }
}
