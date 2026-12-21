using System.Data;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Web Back Office menus. FB_UserMenu holds the definitions synced from code (BackOfficeMenus);
/// UsersSM.WebMenuIds holds each user's assigned MenuIds as '1,2,3'.
/// UsersSM.UsersMenuIds (the WinForms menu codes) is never read or written here.
/// Table changes: docs/user-menu-schema.sql.
/// </summary>
public class UserMenuRepository : IUserMenuRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public UserMenuRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<List<UserMenuRow>> GetMenusAsync()
    {
        const string sql = @"
SELECT MenuId, ParentId, MenuName, MenuGroup, Route, Serial, IsActive
FROM   dbo.FB_UserMenu
ORDER  BY Serial, MenuId";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<UserMenuRow>(sql)).ToList();
    }

    public async Task SyncMenusAsync(IReadOnlyList<MenuDefinition> inserts, IReadOnlyList<MenuDefinition> updates, IReadOnlyList<int> deactivates, string userId)
    {
        const string insertSql = @"
INSERT INTO dbo.FB_UserMenu (MenuId, ParentId, MenuName, MenuGroup, Route, Serial, IsActive, CreatedBy, CreatedDate)
VALUES (@MenuId, @ParentId, @MenuName, @MenuGroup, @Route, @Serial, 1, @UserId, GETDATE())";

        const string updateSql = @"
UPDATE dbo.FB_UserMenu
SET    ParentId = @ParentId, MenuName = @MenuName, MenuGroup = @MenuGroup, Route = @Route, Serial = @Serial,
       IsActive = 1, UpdatedBy = @UserId, UpdatedDate = GETDATE()
WHERE  MenuId = @MenuId";

        const string deactivateSql = @"
UPDATE dbo.FB_UserMenu
SET    IsActive = 0, UpdatedBy = @UserId, UpdatedDate = GETDATE()
WHERE  MenuId = @MenuId";

        using var db = _connectionFactory.CreateConnection();
        db.Open();
        using var tx = db.BeginTransaction();

        foreach (var m in inserts)
            await db.ExecuteAsync(insertSql, ToParameters(m, userId), tx);
        foreach (var m in updates)
            await db.ExecuteAsync(updateSql, ToParameters(m, userId), tx);
        foreach (var id in deactivates)
            await db.ExecuteAsync(deactivateSql, new { MenuId = id, UserId = userId }, tx);

        tx.Commit();
    }

    public async Task<UserMenuAccess?> GetAccessAsync(string userId)
    {
        const string sql = "SELECT TOP 1 userid AS UserId, isAdminUser AS IsAdminUser, WebMenuIds FROM dbo.UsersSM WHERE userid = @UserId";
        using var db = _connectionFactory.CreateConnection();
        return await db.QueryFirstOrDefaultAsync<UserMenuAccess>(sql, new { UserId = userId });
    }

    private const string UserColumns = @"
       userid                                           AS UserId,
       ISNULL(username, '')                             AS UserName,
       ISNULL(Designation, '')                          AS Designation,
       CAST(CASE WHEN LTRIM(RTRIM(ISNULL(isAdminUser, ''))) = 'Y' THEN 1 ELSE 0 END AS bit) AS IsAdmin,
       CAST(ISNULL(up02, 0) AS bit)                     AS HasBackOfficeAccess";

    public async Task<List<BackOfficeUserRow>> GetUsersAsync()
    {
        // Legacy UserWiseMenuDistribution.GetUsers lists every UsersSM user.
        var sql = $"SELECT {UserColumns}, WebMenuIds FROM dbo.UsersSM ORDER BY userid";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<BackOfficeUserRow>(sql)).ToList();
    }

    public async Task<BackOfficeUserDto?> GetUserAsync(string userId)
    {
        var sql = $"SELECT TOP 1 {UserColumns} FROM dbo.UsersSM WHERE userid = @UserId";
        using var db = _connectionFactory.CreateConnection();
        return await db.QueryFirstOrDefaultAsync<BackOfficeUserDto>(sql, new { UserId = userId });
    }

    public async Task<bool> SaveUserMenuIdsAsync(string userId, string menuIds)
    {
        const string sql = "UPDATE dbo.UsersSM SET WebMenuIds = @MenuIds WHERE userid = @UserId";
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync(sql, new { UserId = userId, MenuIds = menuIds }) > 0;
    }

    private static object ToParameters(MenuDefinition m, string userId) => new
    {
        m.MenuId,
        m.ParentId,
        m.MenuName,
        MenuGroup = m.MenuGroup,
        Route = m.Route,
        m.Serial,
        UserId = userId
    };
}
