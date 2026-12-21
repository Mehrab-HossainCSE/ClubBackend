using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy SupplierTypeManagement: SupplierType (SupplierTypeID identity, SupplierTypeName nvarchar(50),
/// CreateBy/UpdateBy nvarchar(50), CreateDate/UpdateDate date).
/// </summary>
public class SupplierTypeRepository : ISupplierTypeRepository
{
    private static readonly TableReference[] References =
    {
        new("Supplier", "SupplierTypeID", "suppliers"),
    };

    private readonly IDbConnectionFactory _connectionFactory;

    public SupplierTypeRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // SelectAll: SELECT ... FROM dbo.SupplierType
    public async Task<List<SupplierTypeDto>> GetAllAsync()
    {
        const string sql = @"
SELECT t.SupplierTypeID AS Id, ISNULL(t.SupplierTypeName, '') AS Name,
       (SELECT COUNT(*) FROM dbo.Supplier s WHERE s.SupplierTypeID = t.SupplierTypeID) AS SupplierCount
FROM dbo.SupplierType t
ORDER BY t.SupplierTypeID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<SupplierTypeDto>(sql)).ToList();
    }

    // Save: duplicate name check, then INSERT (SupplierTypeName, CreateBy, CreateDate = today).
    public async Task<(SetupSaveStatus Status, int Id)> InsertAsync(string name, string userId)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF EXISTS (SELECT 1 FROM dbo.SupplierType WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(SupplierTypeName)) = @Name)
BEGIN ROLLBACK; SELECT 1 AS Status, 0 AS Id; RETURN; END
INSERT INTO dbo.SupplierType (SupplierTypeName, CreateBy, CreateDate) VALUES (@Name, @UserId, CAST(GETDATE() AS date));
DECLARE @Id int = CAST(SCOPE_IDENTITY() AS int);
COMMIT;
SELECT 0 AS Status, @Id AS Id;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id)>(sql, new { Name = name, UserId = userId });
        return ((SetupSaveStatus)row.Status, row.Id);
    }

    // Update: duplicate name check (other ids), then name, UpdateBy, UpdateDate = today.
    public async Task<SetupSaveStatus> UpdateAsync(int id, string name, string userId)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.SupplierType WITH (UPDLOCK, HOLDLOCK) WHERE SupplierTypeID = @Id)
BEGIN ROLLBACK; SELECT 2; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.SupplierType WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(SupplierTypeName)) = @Name AND SupplierTypeID <> @Id)
BEGIN ROLLBACK; SELECT 1; RETURN; END
UPDATE dbo.SupplierType SET SupplierTypeName = @Name, UpdateBy = @UserId, UpdateDate = CAST(GETDATE() AS date) WHERE SupplierTypeID = @Id;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        return (SetupSaveStatus)await db.QuerySingleAsync<int>(sql, new { Id = id, Name = name, UserId = userId });
    }

    public async Task<string?> GetNameAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<string?>(
            "SELECT ISNULL(SupplierTypeName, '') FROM dbo.SupplierType WHERE SupplierTypeID = @Id", new { Id = id });
    }

    public async Task<List<UsageCount>> GetUsageAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await SetupSql.CountReferencesAsync(db, References, id);
    }

    // Delete: Delete from SupplierType WHERE SupplierTypeID = id
    public async Task<bool> DeleteAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync("DELETE FROM dbo.SupplierType WHERE SupplierTypeID = @Id", new { Id = id }) > 0;
    }
}
