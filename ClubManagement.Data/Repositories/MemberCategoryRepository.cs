using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>Legacy dbo.mem_MemberType member categories. No schema changes.</summary>
public class MemberCategoryRepository : IMemberCategoryRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public MemberCategoryRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<List<MemberCategoryDto>> GetAllAsync()
    {
        const string sql = @"
SELECT t.Id AS Id,
       ISNULL(t.Name, '') AS Name,
       COALESCE(t.IsActive, CONVERT(bit, 0)) AS IsActive,
       COALESCE(t.IsSubscribed, CONVERT(bit, 0)) AS IsSubscribed,
       (SELECT COUNT(*) FROM dbo.Customer c WHERE c.CusCategory = t.Name) AS MemberCount
FROM dbo.mem_MemberType t
ORDER BY t.Id";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<MemberCategoryDto>(sql)).ToList();
    }

    public async Task<(SetupSaveStatus Status, int Id)> InsertAsync(MemberCategoryDto category, int userId, string userName)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF EXISTS (SELECT 1 FROM dbo.mem_MemberType WITH (UPDLOCK, HOLDLOCK)
           WHERE LTRIM(RTRIM(Name)) = @Name)
BEGIN ROLLBACK; SELECT 1 AS Status, 0 AS Id; RETURN; END
INSERT INTO dbo.mem_MemberType
    (Name, CreatedBy, CreatedByName, CreatedOn, LastModifiedBy, LastModifiedByName, LastModifiedOn, IsActive, IsSubscribed)
VALUES
    (@Name, @UserId, @UserName, GETDATE(), @UserId, @UserName, GETDATE(), @IsActive, @IsSubscribed);
DECLARE @Id int = CAST(SCOPE_IDENTITY() AS int);
COMMIT;
SELECT 0 AS Status, @Id AS Id;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id)>(sql, new
        {
            category.Name,
            category.IsActive,
            category.IsSubscribed,
            UserId = userId,
            UserName = userName
        });
        return ((SetupSaveStatus)row.Status, row.Id);
    }

    public async Task<SetupSaveStatus> UpdateAsync(MemberCategoryDto category, int userId, string userName)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.mem_MemberType WITH (UPDLOCK, HOLDLOCK) WHERE Id = @Id)
BEGIN ROLLBACK; SELECT 2; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.mem_MemberType WITH (UPDLOCK, HOLDLOCK)
           WHERE LTRIM(RTRIM(Name)) = @Name AND Id <> @Id)
BEGIN ROLLBACK; SELECT 1; RETURN; END
UPDATE dbo.mem_MemberType
SET Name = @Name,
    IsActive = @IsActive,
    IsSubscribed = @IsSubscribed,
    LastModifiedBy = @UserId,
    LastModifiedByName = @UserName,
    LastModifiedOn = GETDATE()
WHERE Id = @Id;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        return (SetupSaveStatus)await db.QuerySingleAsync<int>(sql, new
        {
            category.Id,
            category.Name,
            category.IsActive,
            category.IsSubscribed,
            UserId = userId,
            UserName = userName
        });
    }

    public async Task<string?> GetNameAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<string?>(
            "SELECT ISNULL(Name, '') FROM dbo.mem_MemberType WHERE Id = @Id", new { Id = id });
    }

    public async Task<List<UsageCount>> GetUsageAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        var name = await GetNameAsync(id);
        if (string.IsNullOrEmpty(name))
            return new List<UsageCount>();

        var count = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.Customer WHERE CusCategory = @Name", new { Name = name });
        return count > 0
            ? new List<UsageCount> { new("members", count) }
            : new List<UsageCount>();
    }

    public async Task<bool> DeleteAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync(
            "DELETE FROM dbo.mem_MemberType WHERE Id = @Id", new { Id = id }) > 0;
    }
}
