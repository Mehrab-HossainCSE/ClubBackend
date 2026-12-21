using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy frmNonSalebleInventory with NonSalebleInventoryRepositories: NonSalebleInventory. Purchases, damages and the
/// stock of these items (NonSalebleInventoryPurchase / Damage / Stock) refer to ItemId and keep their own copy of the
/// name, category and cost, which an update here does not change (as legacy).
/// </summary>
// The live database runs at compatibility level 100: no TRY_CAST, OPENJSON or IIF here.
public class NonSalebleItemRepository : INonSalebleItemRepository
{
    private static readonly TableReference[] References =
    {
        new("NonSalebleInventoryStock", "ItemId", "stock rows"),
        new("NonSalebleInventoryPurchase", "ItemId", "purchases"),
        new("NonSalebleInventoryDamage", "ItemId", "damages"),
    };

    private readonly IDbConnectionFactory _connectionFactory;

    public NonSalebleItemRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // SelectAll: order by ItemName. The category name is the category's current one (legacy showed the stored copy).
    public async Task<List<NonSalebleItemDto>> GetAllAsync()
    {
        const string sql = @"
SELECT i.Id, ISNULL(i.ItemId, 0) AS ItemId, ISNULL(i.ItemName, '') AS Name, ISNULL(i.Category, 0) AS CategoryId,
       ISNULL(c.CategoryName, ISNULL(i.CategoryName, '')) AS CategoryName, ISNULL(i.CostValue, 0) AS CostValue
FROM dbo.NonSalebleInventory i
LEFT JOIN dbo.NonSalebleInventoryCategory c ON c.Id = i.Category
ORDER BY i.ItemName, i.Id";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<NonSalebleItemDto>(sql)).ToList();
    }

    // GetCategories: order by CategoryName.
    public async Task<List<SetupOptionDto>> GetCategoriesAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<SetupOptionDto>(
            "SELECT Id, ISNULL(CategoryName, '') AS Name FROM dbo.NonSalebleInventoryCategory ORDER BY CategoryName, Id")).ToList();
    }

    /// <summary>
    /// btnSave_Click, Save or Update, in one transaction. Names are unique (trimmed, any case); the live data has no
    /// repeats. A new item's ItemId is its Id, as every live row has it (legacy gave MAX(Id) + 1 before the insert,
    /// which repeats an ItemId once the newest row has been deleted); should another row already hold that ItemId,
    /// it is one more than the highest ItemId in use.
    /// </summary>
    public async Task<(NonSalebleSaveStatus Status, int Id, int ItemId, string CategoryName)> SaveAsync(
        int id, string name, int categoryId, decimal costValue, string userId)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
DECLARE @ItemId int = 0;
IF @Id > 0
BEGIN
    SELECT @ItemId = ISNULL(ItemId, 0) FROM dbo.NonSalebleInventory WITH (UPDLOCK, HOLDLOCK) WHERE Id = @Id;
    IF @@ROWCOUNT = 0 BEGIN ROLLBACK; SELECT 2 AS Status, 0 AS Id, 0 AS ItemId, N'' AS CategoryName; RETURN; END
END
DECLARE @CategoryName nvarchar(50);
SELECT @CategoryName = ISNULL(CategoryName, '') FROM dbo.NonSalebleInventoryCategory WITH (HOLDLOCK) WHERE Id = @CategoryId;
IF @@ROWCOUNT = 0 BEGIN ROLLBACK; SELECT 3 AS Status, 0 AS Id, 0 AS ItemId, N'' AS CategoryName; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.NonSalebleInventory WITH (UPDLOCK, HOLDLOCK)
           WHERE LOWER(LTRIM(RTRIM(ItemName))) = LOWER(@Name) AND Id <> @Id)
BEGIN ROLLBACK; SELECT 1 AS Status, 0 AS Id, 0 AS ItemId, N'' AS CategoryName; RETURN; END

IF @Id > 0
    UPDATE dbo.NonSalebleInventory
    SET Category = @CategoryId, CategoryName = @CategoryName, ItemName = @Name, CostValue = @CostValue,
        UpdateBy = @UserId, UpdateDate = GETDATE()
    WHERE Id = @Id;
ELSE
BEGIN
    INSERT INTO dbo.NonSalebleInventory (Category, CategoryName, ItemName, CostValue, CreateBy, CreateDate)
    VALUES (@CategoryId, @CategoryName, @Name, @CostValue, @UserId, GETDATE());
    SET @Id = CAST(SCOPE_IDENTITY() AS int);
    SET @ItemId = @Id;
    IF EXISTS (SELECT 1 FROM dbo.NonSalebleInventory WHERE ItemId = @ItemId)
       OR EXISTS (SELECT 1 FROM dbo.NonSalebleInventoryStock WHERE ItemId = @ItemId)
       OR EXISTS (SELECT 1 FROM dbo.NonSalebleInventoryPurchase WHERE ItemId = @ItemId)
       OR EXISTS (SELECT 1 FROM dbo.NonSalebleInventoryDamage WHERE ItemId = @ItemId)
        SET @ItemId = 1 + (SELECT MAX(v) FROM (
            SELECT MAX(ItemId) AS v FROM dbo.NonSalebleInventory
            UNION ALL SELECT MAX(ItemId) FROM dbo.NonSalebleInventoryStock
            UNION ALL SELECT MAX(ItemId) FROM dbo.NonSalebleInventoryPurchase
            UNION ALL SELECT MAX(ItemId) FROM dbo.NonSalebleInventoryDamage) m);
    UPDATE dbo.NonSalebleInventory SET ItemId = @ItemId WHERE Id = @Id;
END
COMMIT;
SELECT 0 AS Status, @Id AS Id, @ItemId AS ItemId, @CategoryName AS CategoryName;";

        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id, int ItemId, string CategoryName)>(sql, new
        {
            Id = id,
            Name = name,
            CategoryId = categoryId,
            CostValue = costValue,
            UserId = userId,
        });
        return ((NonSalebleSaveStatus)row.Status, row.Id, row.ItemId, row.CategoryName ?? string.Empty);
    }

    public async Task<(int ItemId, string Name)?> GetKeyAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        var rows = (await db.QueryAsync<(int ItemId, string Name)>(
            "SELECT ISNULL(ItemId, 0) AS ItemId, ISNULL(ItemName, '') AS Name FROM dbo.NonSalebleInventory WHERE Id = @Id", new { Id = id })).ToList();
        return rows.Count == 0 ? null : rows[0];
    }

    public async Task<List<UsageCount>> GetUsageAsync(int itemId)
    {
        using var db = _connectionFactory.CreateConnection();
        return await SetupSql.CountReferencesAsync(db, References, itemId);
    }

    // Delete(model, "Id"): delete by Id.
    public async Task<bool> DeleteAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync("DELETE FROM dbo.NonSalebleInventory WHERE Id = @Id", new { Id = id }) > 0;
    }
}
