using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>Legacy UnitTypeManagement: UnitType (ID identity, UnitName nvarchar(50)).</summary>
public class UnitTypeRepository : IUnitTypeRepository
{
    /// <summary>What refers to a unit id. Tables missing from a database are skipped.</summary>
    private static readonly TableReference[] References =
    {
        new("RawMeterial", "UnitTypeID", "raw materials"),
        new("RawMeterial", "ReceipeUnitTypeId", "raw materials"),
        new("ItemRecipe", "UnitId", "item recipe lines"),
        new("OptionsRecipe", "UnitId", "option recipe lines"),
        new("AddonsRecipe", "UnitId", "add-on recipe lines"),
        new("RawMaterialStock", "UnitId", "stock rows"),
        new("RawMaterialStockKitchen", "UnitId", "kitchen stock rows"),
        new("PreparationItemProduction", "UnitId", "production rows"),
    };

    private readonly IDbConnectionFactory _connectionFactory;

    public UnitTypeRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // GetUnitTypes: SELECT ID, UnitName FROM UnitType
    public async Task<List<UnitTypeDto>> GetAllAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<UnitTypeDto>("SELECT ID AS Id, ISNULL(UnitName, '') AS Name FROM dbo.UnitType ORDER BY ID")).ToList();
    }

    public async Task<(SetupSaveStatus Status, int Id)> InsertAsync(string name)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF EXISTS (SELECT 1 FROM dbo.UnitType WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(UnitName)) = @Name)
BEGIN ROLLBACK; SELECT 1 AS Status, 0 AS Id; RETURN; END
INSERT INTO dbo.UnitType (UnitName) VALUES (@Name);
DECLARE @Id int = CAST(SCOPE_IDENTITY() AS int);
COMMIT;
SELECT 0 AS Status, @Id AS Id;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id)>(sql, new { Name = name });
        return ((SetupSaveStatus)row.Status, row.Id);
    }

    public async Task<SetupSaveStatus> UpdateAsync(int id, string name)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.UnitType WITH (UPDLOCK, HOLDLOCK) WHERE ID = @Id)
BEGIN ROLLBACK; SELECT 2; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.UnitType WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(UnitName)) = @Name AND ID <> @Id)
BEGIN ROLLBACK; SELECT 1; RETURN; END
UPDATE dbo.UnitType SET UnitName = @Name WHERE ID = @Id;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        return (SetupSaveStatus)await db.QuerySingleAsync<int>(sql, new { Id = id, Name = name });
    }

    public async Task<List<UsageCount>> GetUsageAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await SetupSql.CountReferencesAsync(db, References, id);
    }

    public async Task<string?> GetNameAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<string?>("SELECT UnitName FROM dbo.UnitType WHERE ID = @Id", new { Id = id });
    }

    // btnDelete_Click: Delete from UnitType Where ID = code
    public async Task<bool> DeleteAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync("DELETE FROM dbo.UnitType WHERE ID = @Id", new { Id = id }) > 0;
    }
}
