using ClubManagement.Data.Interfaces;
using ClubManagement.Models.Entities;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Login queries taken from the legacy WinForms application:
///  - BackOfficeLogin.ExistUser / GetUserRight  (UsersSM, up02)
///  - WaiterRepositories.IsWaiterValid           (WaiterSetup, IsActive = 'Y')
/// The SQL is the same lookup, but parameterized. Waiters are identified by LogInName,
/// as the legacy Front Office does (SalesNewMenuUI.UserId = login name).
/// </summary>
public class AuthRepository : IAuthRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public AuthRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<LoginUser?> FindBackOfficeUserAsync(string userId, string passwordHash)
    {
        const string sql = @"
SELECT TOP 1
       userid                           AS UserId,
       ISNULL(username, userid)         AS UserName,
       CAST(ISNULL(up02, 0) AS bit)     AS HasBackOfficeAccess
FROM   UsersSM
WHERE  userid = @UserId
  AND  [Password] = @PasswordHash";

        using var connection = _connectionFactory.CreateConnection();
        return await connection.QueryFirstOrDefaultAsync<LoginUser>(sql, new { UserId = userId, PasswordHash = passwordHash });
    }

    public async Task<LoginUser?> FindActiveWaiterAsync(string logInName, string password)
    {
        const string sql = @"
SELECT TOP 1
       LogInName                        AS UserId,
       ISNULL(WaiterName, LogInName)    AS UserName,
       CAST(0 AS bit)                   AS HasBackOfficeAccess
FROM   WaiterSetup
WHERE  LogInName = @LogInName
  AND  [Password] = @Password
  AND  IsActive = 'Y'";

        using var connection = _connectionFactory.CreateConnection();
        return await connection.QueryFirstOrDefaultAsync<LoginUser>(sql, new { LogInName = logInName, Password = password });
    }
}
