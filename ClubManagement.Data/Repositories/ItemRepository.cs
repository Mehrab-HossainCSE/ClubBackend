using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy ItemCreateUI ("Item Management"): Items. Its trigger trg_Item_Log copies every update and delete to
/// Item_Log. Columns the legacy form hides (Item_Image, Image_Path, CPU, IsOptionsPrice, and PrinterName while
/// item-wise printers are off) are set as legacy set them on insert and never changed by an update.
/// </summary>
// The live database runs at compatibility level 100: no TRY_CAST, OPENJSON or IIF here.
public class ItemRepository : IItemRepository
{
    /// <summary>What refers to an item by its Item_id (all kept as text). Tables missing from a database are skipped.</summary>
    private static readonly TableReference[] References =
    {
        new("Sale", "Item_id", "sale lines", IsText: true),
        new("ItemsOptions", "Item_id", "item options", IsText: true),
        new("ItemRecipe", "ItemId", "recipe lines", IsText: true),
        new("ItemStock", "ItemId", "stock rows", IsText: true),
        new("ItemProduction", "ItemId", "productions", IsText: true),
        new("ItemProductionDetails", "ItemId", "production lines", IsText: true),
        new("SaleRawMaterial", "Item_id", "sale consumption rows", IsText: true),
        new("SaleRawMaterialPreProduction", "Item_id", "pre-production consumption rows", IsText: true),
        new("RawMaterialConsumtion", "ItemId", "consumption rows", IsText: true),
        new("DeleteSale", "ItemId", "voided sale lines", IsText: true),
        new("CookInstructionInvoice", "Item_id", "cooking instructions", IsText: true),
        new("OptionsStock", "Item_id", "option stock rows", IsText: true),
        new("OptionsReceiveChallan", "Item_id", "option receive rows", IsText: true),
        new("BannerSetup", "ItemId", "banners", IsText: true),
        new("TempSales", "Item_id", "open order lines", IsText: true),
        new("TempHoldSales", "Item_id", "held order lines", IsText: true),
        new("TempSalesPrint", "Item_id", "unprinted order lines", IsText: true),
        new("TempSalesVoid", "Item_id", "unsaved void lines", IsText: true),
    };

    private readonly IDbConnectionFactory _connectionFactory;

    public ItemRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    /// <summary>SetItemsList + dgvItemsList_CellDoubleClick in one read: every column the form shows, by item name.</summary>
    public async Task<List<ItemDto>> GetAllAsync()
    {
        const string sql = @"
SELECT i.ID AS Id, LTRIM(RTRIM(i.Item_id)) AS ItemId, ISNULL(i.Item_name, '') AS Name,
       ISNULL(i.Item_name_invoice, '') AS NameInvoice,
       LTRIM(RTRIM(i.Item_CategoryId)) AS CategoryId, ISNULL(c.Category_Name, '') AS CategoryName,
       k.KitchenId, ISNULL(d.DepartmentName, '') AS KitchenName,
       ISNULL(i.Item_RegularPrice, 0) AS RegularPrice, ISNULL(i.Item_HHPrice, 0) AS HhPrice,
       ISNULL(i.VatPercent, 0) AS VatPercent, ISNULL(i.SDPercent, 0) AS SdPercent, ISNULL(i.ProfitPercent, 0) AS ProfitPercent,
       CAST(ISNULL(i.BrandId, 0) AS int) AS BrandId,
       CASE WHEN ISNULL(i.BrandId, 0) = 0 THEN 'Non Brand' ELSE ISNULL(b.BrandName, '') END AS BrandName,
       ISNULL(i.PrinterName, '') AS PrinterName,
       CAST(CASE WHEN i.DiscAplicable = 'Y' THEN 1 ELSE 0 END AS bit) AS IsDiscountApplicable,
       CAST(CASE WHEN i.IsOptionsAvailable = 'Y' THEN 1 ELSE 0 END AS bit) AS IsOptionsAvailable,
       CAST(CASE WHEN i.IsInventory = 'Y' THEN 1 ELSE 0 END AS bit) AS IsInventory,
       CAST(CASE WHEN i.HHApplicable = 'Y' THEN 1 ELSE 0 END AS bit) AS IsHhApplicable,
       CAST(CASE WHEN i.IsActive = 'Y' THEN 1 ELSE 0 END AS bit) AS IsActive,
       CAST(CASE WHEN i.isPreProductionItem = 'Y' THEN 1 ELSE 0 END AS bit) AS IsPreProduction
FROM dbo.Items i
LEFT JOIN dbo.Category c ON c.Category_Id = i.Item_CategoryId
CROSS APPLY (SELECT CASE WHEN LTRIM(RTRIM(i.Department)) <> '' AND LTRIM(RTRIM(i.Department)) NOT LIKE '%[^0-9]%'
                         AND LEN(LTRIM(RTRIM(i.Department))) <= 9 THEN CAST(LTRIM(RTRIM(i.Department)) AS int) END AS KitchenId) k
LEFT JOIN dbo.Department d ON d.ID = k.KitchenId
LEFT JOIN dbo.Brand b ON b.BrandId = i.BrandId
ORDER BY i.Item_name, i.ID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<ItemDto>(sql)).ToList();
    }

    // LoadCategory: legacy listed only the first main category's categories (the live database has one main category).
    public async Task<List<ItemCategoryOptionDto>> GetCategoriesAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<ItemCategoryOptionDto>(
            "SELECT LTRIM(RTRIM(Category_Id)) AS Id, ISNULL(Category_Name, '') AS Name FROM dbo.Category ORDER BY Category_Name, Category_Id")).ToList();
    }

    // GetDepartmentInfo: Select * from [Department] Order by DepartmentName
    public async Task<List<SetupOptionDto>> GetKitchensAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<SetupOptionDto>(
            "SELECT ID AS Id, ISNULL(DepartmentName, '') AS Name FROM dbo.Department ORDER BY DepartmentName, ID")).ToList();
    }

    // LoadBrand: SELECT * FROM BRAND (legacy adds "Non Brand" = 0 in front; the service does).
    public async Task<List<SetupOptionDto>> GetBrandsAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        if (await db.ExecuteScalarAsync<int?>("SELECT OBJECT_ID('dbo.Brand', 'U')") is null)
        {
            return new List<SetupOptionDto>();
        }

        return (await db.QueryAsync<SetupOptionDto>(
            "SELECT CAST(BrandId AS int) AS Id, ISNULL(BrandName, '') AS Name FROM dbo.Brand WHERE BrandId > 0 ORDER BY BrandId")).ToList();
    }

    public async Task<bool> IsItemWisePrinterAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        var flag = await db.ExecuteScalarAsync<string?>("SELECT TOP 1 LTRIM(RTRIM(ISNULL(ItemWisePrinter, ''))) FROM dbo.SoftwareConfiguration");
        return string.Equals(flag, "Y", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<List<string>> GetPrinterNamesAsync()
    {
        // SetupSql.PrinterNamesInUse plus the names items already print to.
        const string sql = @"
SELECT DISTINCT LTRIM(RTRIM(PrinterName)) AS PrinterName FROM (
    SELECT PrinterName FROM dbo.Department
    UNION ALL
    SELECT PrinterName FROM dbo.Area
    UNION ALL
    SELECT PrinterName FROM dbo.Items
) p
WHERE LTRIM(RTRIM(ISNULL(PrinterName, ''))) <> ''
ORDER BY 1";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<string>(sql)).ToList();
    }

    /// <summary>
    /// btnSave_Click, Save or Update, in one transaction. A new item's Item_id is the next number after the highest
    /// numeric Item_id (legacy took the Item_id of the newest row plus one: the same number on today's data).
    /// Created and updated dates are the day only, as legacy wrote them (DateTime.Now.ToShortDateString()).
    /// </summary>
    public async Task<(ItemSaveStatus Status, int Id, string ItemId)> SaveAsync(ItemDto item, bool writePrinter, string userId)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
DECLARE @ItemId nvarchar(20);
IF @Id > 0
BEGIN
    SELECT @ItemId = LTRIM(RTRIM(Item_id)) FROM dbo.Items WITH (UPDLOCK, HOLDLOCK) WHERE ID = @Id;
    IF @@ROWCOUNT = 0 BEGIN ROLLBACK; SELECT 2 AS Status, 0 AS Id, N'' AS ItemId; RETURN; END
END
IF NOT EXISTS (SELECT 1 FROM dbo.Category WITH (HOLDLOCK) WHERE Category_Id = @CategoryId)
BEGIN ROLLBACK; SELECT 3 AS Status, 0 AS Id, N'' AS ItemId; RETURN; END
IF NOT EXISTS (SELECT 1 FROM dbo.Department WITH (HOLDLOCK) WHERE ID = @KitchenId)
BEGIN ROLLBACK; SELECT 4 AS Status, 0 AS Id, N'' AS ItemId; RETURN; END
IF @BrandId <> 0 AND (OBJECT_ID('dbo.Brand', 'U') IS NULL
    OR NOT EXISTS (SELECT 1 FROM dbo.Brand WITH (HOLDLOCK) WHERE BrandId = @BrandId))
BEGIN ROLLBACK; SELECT 5 AS Status, 0 AS Id, N'' AS ItemId; RETURN; END

DECLARE @Today datetime = DATEADD(day, DATEDIFF(day, 0, GETDATE()), 0);
DECLARE @Kitchen nvarchar(30) = CAST(@KitchenId AS nvarchar(30));

IF @Id > 0
    UPDATE dbo.Items
    SET Item_CategoryId = @CategoryId, Item_name = @Name, Item_name_invoice = @NameInvoice,
        Item_RegularPrice = @RegularPrice, Item_HHPrice = @HhPrice, Department = @Kitchen,
        DiscAplicable = @Disc, IsOptionsAvailable = @Options, IsInventory = @Inventory, HHApplicable = @Hh,
        IsActive = @Active, BrandId = @BrandId, VatPercent = @VatPercent, SDPercent = @SdPercent,
        ProfitPercent = @ProfitPercent, isPreProductionItem = @PreProduction,
        PrinterName = CASE WHEN @WritePrinter = 1 THEN @PrinterName ELSE PrinterName END,
        UpdatedDate = @Today, UpdatedBy = @UserId
    WHERE ID = @Id;
ELSE
BEGIN
    DECLARE @Next int = 1 + ISNULL((
        SELECT MAX(CAST(LTRIM(RTRIM(Item_id)) AS int)) FROM dbo.Items WITH (UPDLOCK, HOLDLOCK)
        WHERE LTRIM(RTRIM(Item_id)) <> '' AND LTRIM(RTRIM(Item_id)) NOT LIKE '%[^0-9]%' AND LEN(LTRIM(RTRIM(Item_id))) <= 9), 0);
    SET @ItemId = CAST(@Next AS nvarchar(20));
    INSERT INTO dbo.Items (Item_CategoryId, Item_id, Item_name, Item_name_invoice, Item_RegularPrice, Item_HHPrice,
                           CPU, Department, DiscAplicable, CreatedDate, PrinterName, IsOptionsAvailable, IsInventory,
                           IsOptionsPrice, HHApplicable, IsActive, BrandId, VatPercent, SDPercent, ProfitPercent,
                           isPreProductionItem, CreatedBy)
    VALUES (@CategoryId, @ItemId, @Name, @NameInvoice, @RegularPrice, @HhPrice,
            0, @Kitchen, @Disc, @Today, CASE WHEN @WritePrinter = 1 THEN @PrinterName ELSE N'' END, @Options, @Inventory,
            N'N', @Hh, @Active, @BrandId, @VatPercent, @SdPercent, @ProfitPercent,
            @PreProduction, @UserId);
    SET @Id = CAST(SCOPE_IDENTITY() AS int);
END
COMMIT;
SELECT 0 AS Status, @Id AS Id, @ItemId AS ItemId;";

        static string Yn(bool flag) => flag ? "Y" : "N";

        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id, string ItemId)>(sql, new
        {
            item.Id,
            item.CategoryId,
            item.KitchenId,
            Name = new DbString { Value = item.Name, IsAnsi = true, Length = 200 },
            item.NameInvoice,
            item.RegularPrice,
            item.HhPrice,
            item.VatPercent,
            item.SdPercent,
            item.ProfitPercent,
            item.BrandId,
            item.PrinterName,
            WritePrinter = writePrinter,
            Disc = Yn(item.IsDiscountApplicable),
            Options = Yn(item.IsOptionsAvailable),
            Inventory = Yn(item.IsInventory),
            Hh = Yn(item.IsHhApplicable),
            Active = Yn(item.IsActive),
            PreProduction = Yn(item.IsPreProduction),
            UserId = userId,
        });
        return ((ItemSaveStatus)row.Status, row.Id, row.ItemId ?? string.Empty);
    }

    public async Task<(string ItemId, string Name)?> GetKeyAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        var rows = (await db.QueryAsync<(string ItemId, string Name)>(
            "SELECT LTRIM(RTRIM(Item_id)) AS ItemId, ISNULL(Item_name, '') AS Name FROM dbo.Items WHERE ID = @Id", new { Id = id })).ToList();
        return rows.Count == 0 ? null : rows[0];
    }

    public async Task<List<UsageCount>> GetUsageAsync(string itemId)
    {
        using var db = _connectionFactory.CreateConnection();
        return await SetupSql.CountReferencesAsync(db, References, itemId);
    }

    // btnDelete_Click: delete from Items where Item_id = id (by ID here).
    public async Task<bool> DeleteAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync("DELETE FROM dbo.Items WHERE ID = @Id", new { Id = id }) > 0;
    }
}
