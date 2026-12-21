using ClubManagement.Data.Interfaces;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>Legacy BackOfficeLogin reads these UsersSM flags at sign-in; the web reads them per request.</summary>
public class UserPermissionRepository : IUserPermissionRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public UserPermissionRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<bool> HasDeletePermissionAsync(string userId)
    {
        const string sql = "SELECT TOP 1 LTRIM(RTRIM(ISNULL(isDeletePermission, ''))) FROM dbo.UsersSM WHERE UserId = @UserId";
        using var db = _connectionFactory.CreateConnection();
        var flag = await db.ExecuteScalarAsync<string?>(sql, new { UserId = userId });
        return string.Equals(flag, "Y", StringComparison.OrdinalIgnoreCase);
    }
}
