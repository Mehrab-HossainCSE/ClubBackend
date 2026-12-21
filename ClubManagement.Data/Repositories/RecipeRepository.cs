using System.Text;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy ItemRecipeRepository, OptionsRecipeRepository and AddonsRecipeRepositories: ItemRecipe, OptionsRecipe and
/// AddonsRecipe (one row per raw material of an item, option or add-on). Each table has an AFTER UPDATE, DELETE log
/// trigger. The live database runs at compatibility level 100: no TRY_CAST, OPENJSON or IIF here.
/// </summary>
public class RecipeRepository : IRecipeRepository
{
    /// <summary>Where each kind keeps its recipe and its owners. Names are code constants, never user input.</summary>
    private sealed record KindTables(string RecipeTable, string OwnerColumn, string OwnerTable, string OwnerIdColumn);

    private static KindTables Tables(RecipeKind kind) => kind switch
    {
        RecipeKind.Item => new("ItemRecipe", "ItemId", "Items", "Item_id"),
        RecipeKind.Option => new("OptionsRecipe", "OptionsID", "Options", "OptionsID"),
        RecipeKind.Addon => new("AddonsRecipe", "AddonsID", "AddonsSetup", "AddonsID"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>
    /// The cost of one recipe unit: the stock CPU / conversion rate (legacy's recipe grid and the sale costing),
    /// or RawMeterial.ReceipeCPU (what legacy showed for a newly added line) while there is no stock row.
    /// </summary>
    private const string RecipeCpuSql = @"
CAST(ROUND(CASE WHEN stock.CPU IS NOT NULL AND m.ConversionRate > 0 THEN stock.CPU / m.ConversionRate
                ELSE ISNULL(m.ReceipeCPU, 0) END, 4) AS decimal(19, 4))";

    private const string StockApply = @"
OUTER APPLY (SELECT TOP (1) s.CPU FROM dbo.RawMaterialStock s WHERE s.RawMeterialId = m.ID ORDER BY s.CPU DESC) stock";

    private readonly IDbConnectionFactory _connectionFactory;

    public RecipeRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    /// <summary>
    /// Items: CategoryRepositories.SelectByItemsInInventory / ItemRepositories.SelectAllByCategoryID (active inventory
    /// items). Options: OptionsRepositories.SelectAll (IsInventory = 1). Add-ons: AddonsRepositories.SelectAll
    /// filtered on IsInventory.
    /// </summary>
    public async Task<List<RecipeOwnerDto>> GetOwnersAsync(RecipeKind kind)
    {
        var sql = kind switch
        {
            RecipeKind.Item => @"
SELECT LTRIM(RTRIM(Item_id)) AS Id, ISNULL(Item_name, '') AS Name, LTRIM(RTRIM(Item_CategoryId)) AS CategoryId,
       ISNULL(Item_RegularPrice, 0) AS RegularPrice, ISNULL(Item_HHPrice, 0) AS HhPrice, ISNULL(ProfitPercent, 0) AS ProfitPercent
FROM dbo.Items WHERE IsActive = 'Y' AND IsInventory = 'Y'
ORDER BY Item_name, ID",
            RecipeKind.Option => @"
SELECT LTRIM(RTRIM(OptionsID)) AS Id, ISNULL(OptionsName, '') AS Name, NULL AS CategoryId,
       ISNULL(RegularPrice, 0) AS RegularPrice, ISNULL(HHPrice, 0) AS HhPrice, ISNULL(ProfitPercent, 0) AS ProfitPercent
FROM dbo.Options WHERE IsInventory = 1
ORDER BY OptionsName, OptionsID",
            _ => @"
SELECT LTRIM(RTRIM(AddonsID)) AS Id, ISNULL(AddonsName, '') AS Name, NULL AS CategoryId,
       ISNULL(AddonsPrice, 0) AS RegularPrice, NULL AS HhPrice, ISNULL(ProfitPercent, 0) AS ProfitPercent
FROM dbo.AddonsSetup WHERE IsInventory = 1
ORDER BY AddonsName, AddonsID",
        };
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<RecipeOwnerDto>(sql)).ToList();
    }

    // SelectByItemsInInventory: categories that have active inventory items, by name.
    public async Task<List<ItemCategoryOptionDto>> GetItemCategoriesAsync()
    {
        const string sql = @"
SELECT LTRIM(RTRIM(Category_Id)) AS Id, ISNULL(Category_Name, '') AS Name FROM dbo.Category
WHERE Category_Id IN (SELECT Item_CategoryId FROM dbo.Items WHERE IsActive = 'Y' AND IsInventory = 'Y')
ORDER BY Category_Name, Category_Id";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<ItemCategoryOptionDto>(sql)).ToList();
    }

    // RawMeterialGroupRepository.SelectAll
    public async Task<List<SetupOptionDto>> GetGroupsAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<SetupOptionDto>(
            "SELECT ID AS Id, ISNULL(GroupName, '') AS Name FROM dbo.RawMeterialGroup ORDER BY ID")).ToList();
    }

    // RawMeterialRepository.SelectAll: name, group, recipe unit and recipe CPU.
    public async Task<List<RecipeRawMaterialDto>> GetRawMaterialsAsync()
    {
        var sql = $@"
SELECT m.ID AS Id, ISNULL(m.Name, '') AS Name, ISNULL(m.GroupID, 0) AS GroupId,
       ISNULL(m.ReceipeUnitTypeId, 0) AS UnitId, ISNULL(u.UnitName, '') AS UnitName, {RecipeCpuSql} AS RecipeCpu
FROM dbo.RawMeterial m
LEFT JOIN dbo.UnitType u ON u.ID = m.ReceipeUnitTypeId
{StockApply}
ORDER BY m.Name, m.ID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<RecipeRawMaterialDto>(sql)).ToList();
    }

    public async Task<bool> OwnerExistsAsync(RecipeKind kind, string ownerId)
    {
        var t = Tables(kind);
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) FROM dbo.[{t.OwnerTable}] WHERE [{t.OwnerIdColumn}] = @Owner", new { Owner = ownerId }) > 0;
    }

    /// <summary>SelectAll(id): the saved lines in the order they were entered, with the recipe-wide values of the first.</summary>
    public async Task<RecipeDto> GetRecipeAsync(RecipeKind kind, string ownerId)
    {
        var t = Tables(kind);
        var sql = $@"
SELECT r.RawMaterialID AS RawMaterialId, ISNULL(m.Name, '') AS RawMaterialName, ISNULL(m.GroupID, 0) AS GroupId,
       ISNULL(r.RecipeQty, 0) AS RecipeQty, r.UnitId, ISNULL(u.UnitName, '') AS UnitName, {RecipeCpuSql} AS RecipeCpu,
       ISNULL(r.StandardQty, 1) AS StandardQty, ISNULL(r.OtherCost, 0) AS OtherCost, ISNULL(r.OtherCostPercent, 0) AS OtherCostPercent
FROM dbo.[{t.RecipeTable}] r
INNER JOIN dbo.RawMeterial m ON m.ID = r.RawMaterialID
LEFT JOIN dbo.UnitType u ON u.ID = r.UnitId
{StockApply}
WHERE r.[{t.OwnerColumn}] = @Owner
ORDER BY r.ID";
        using var db = _connectionFactory.CreateConnection();
        var rows = (await db.QueryAsync<RecipeRow>(sql, new { Owner = ownerId })).ToList();
        var recipe = new RecipeDto { OwnerId = ownerId };
        if (rows.Count > 0)
        {
            recipe.StandardQty = rows[0].StandardQty;
            recipe.OtherCost = rows[0].OtherCost;
            recipe.OtherCostPercent = rows[0].OtherCostPercent;
        }

        recipe.Lines = rows.Select(r => new RecipeLineDto
        {
            RawMaterialId = r.RawMaterialId,
            RawMaterialName = r.RawMaterialName,
            GroupId = r.GroupId,
            RecipeQty = r.RecipeQty,
            UnitId = r.UnitId,
            UnitName = r.UnitName,
            RecipeCpu = r.RecipeCpu,
        }).ToList();
        return recipe;
    }

    /// <summary>Legacy sp_getRecipyReport: active inventory items in the chosen category/item, with their recipe lines.</summary>
    public async Task<List<RecipeReportRow>> GetItemRecipeReportAsync(string categoryId, string itemId)
    {
        var sql = $@"
SELECT LTRIM(RTRIM(i.Item_id)) AS ItemId, ISNULL(i.Item_name, '') AS ItemName,
       ISNULL(r.StandardQty, 1) AS StandardQty, CONVERT(varchar(20), m.ID) AS ElementCode,
       ISNULL(m.Name, '') AS ElementName, ISNULL(r.RecipeQty, 0) AS RecipeQty,
       ISNULL(u.UnitName, '') AS UnitName, ISNULL(r.ElementType, 'RawMaterial') AS ElementType,
       {RecipeCpuSql} AS CPU,
       CAST(ROUND({RecipeCpuSql} * ISNULL(r.RecipeQty, 0), 2) AS decimal(19, 2)) AS Cost,
       ISNULL(r.SalesPercent, 0) AS SalesPercent, ISNULL(r.OtherCostPercent, 0) AS OtherPercent
FROM dbo.ItemRecipe r
INNER JOIN dbo.Items i ON i.Item_id = r.ItemId
INNER JOIN dbo.RawMeterial m ON m.ID = r.RawMaterialID
LEFT JOIN dbo.UnitType u ON u.ID = r.UnitId
{StockApply}
WHERE i.IsActive = 'Y' AND i.IsInventory = 'Y'
  AND (@CategoryId = @All OR i.Item_CategoryId = @CategoryId)
  AND (@ItemId = @All OR i.Item_id = @ItemId)
ORDER BY i.Item_name, i.Item_id, r.ID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<RecipeReportRow>(sql, new
        {
            CategoryId = categoryId,
            ItemId = itemId,
            All = RecipeReportRequest.All
        })).ToList();
    }

    /// <summary>
    /// btnSave_Click in one transaction. Legacy deleted every line and inserted the list again (not in a transaction);
    /// here lines no longer listed are deleted, changed lines updated (UpdateBy/UpdateDate) and new lines inserted
    /// with the raw material's recipe unit, so the log triggers record only what changed and kept lines keep their
    /// unit and creation details.
    /// </summary>
    public async Task<(RecipeSaveStatus Status, int MissingRawMaterialId)> SaveAsync(
        RecipeKind kind, string ownerId, decimal standardQty, decimal otherCost, decimal otherCostPercent,
        IReadOnlyList<(int RawMaterialId, decimal RecipeQty)> lines, string userId)
    {
        var t = Tables(kind);
        var parameters = new DynamicParameters();
        parameters.Add("Owner", ownerId);
        parameters.Add("Std", standardQty);
        parameters.Add("OtherCost", otherCost);
        parameters.Add("OtherPercent", otherCostPercent);
        parameters.Add("UserId", userId);

        var values = new StringBuilder();
        for (var i = 0; i < lines.Count; i++)
        {
            values.Append(i == 0 ? "" : ", ").Append($"(@R{i}, @Q{i})");
            parameters.Add($"R{i}", lines[i].RawMaterialId);
            parameters.Add($"Q{i}", lines[i].RecipeQty);
        }

        var sql = $@"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.[{t.OwnerTable}] WITH (HOLDLOCK) WHERE [{t.OwnerIdColumn}] = @Owner)
BEGIN ROLLBACK; SELECT 2 AS Status, 0 AS Missing; RETURN; END

DECLARE @Lines TABLE (RawMaterialID int NOT NULL PRIMARY KEY, RecipeQty money NOT NULL);
INSERT INTO @Lines (RawMaterialID, RecipeQty) VALUES {values};

DECLARE @Missing int = (SELECT TOP (1) l.RawMaterialID FROM @Lines l
                        WHERE NOT EXISTS (SELECT 1 FROM dbo.RawMeterial m WITH (HOLDLOCK) WHERE m.ID = l.RawMaterialID));
IF @Missing IS NOT NULL BEGIN ROLLBACK; SELECT 3 AS Status, @Missing AS Missing; RETURN; END

DECLARE @Today date = CAST(GETDATE() AS date);

DELETE r FROM dbo.[{t.RecipeTable}] r WITH (UPDLOCK, HOLDLOCK)
WHERE r.[{t.OwnerColumn}] = @Owner AND NOT EXISTS (SELECT 1 FROM @Lines l WHERE l.RawMaterialID = r.RawMaterialID);

UPDATE r
SET RecipeQty = l.RecipeQty, StandardQty = @Std, OtherCost = @OtherCost, OtherCostPercent = @OtherPercent,
    UpdateBy = @UserId, UpdateDate = @Today
FROM dbo.[{t.RecipeTable}] r
INNER JOIN @Lines l ON l.RawMaterialID = r.RawMaterialID
WHERE r.[{t.OwnerColumn}] = @Owner
  AND (ISNULL(r.RecipeQty, -1) <> l.RecipeQty OR ISNULL(r.StandardQty, -1) <> @Std
       OR ISNULL(r.OtherCost, -1) <> @OtherCost OR ISNULL(r.OtherCostPercent, -1) <> @OtherPercent);

INSERT INTO dbo.[{t.RecipeTable}] ([{t.OwnerColumn}], StandardQty, RawMaterialID, RecipeQty, UnitId, ElementType,
                                   SalesPercent, OtherCost, OtherCostPercent, CreateBy, CreateDate)
SELECT @Owner, @Std, l.RawMaterialID, l.RecipeQty, m.ReceipeUnitTypeId, N'RawMaterial', 0, @OtherCost, @OtherPercent, @UserId, @Today
FROM @Lines l
INNER JOIN dbo.RawMeterial m ON m.ID = l.RawMaterialID
WHERE NOT EXISTS (SELECT 1 FROM dbo.[{t.RecipeTable}] r WHERE r.[{t.OwnerColumn}] = @Owner AND r.RawMaterialID = l.RawMaterialID);
COMMIT;
SELECT 0 AS Status, 0 AS Missing;";

        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Missing)>(sql, parameters);
        return ((RecipeSaveStatus)row.Status, row.Missing);
    }

    private sealed class RecipeRow
    {
        public int RawMaterialId { get; set; }
        public string RawMaterialName { get; set; } = string.Empty;
        public int GroupId { get; set; }
        public decimal RecipeQty { get; set; }
        public int? UnitId { get; set; }
        public string UnitName { get; set; } = string.Empty;
        public decimal RecipeCpu { get; set; }
        public decimal StandardQty { get; set; }
        public decimal OtherCost { get; set; }
        public decimal OtherCostPercent { get; set; }
    }
}
