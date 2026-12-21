using System.Data;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy MainCategoryUI: MainCategory (ID identity, MainCategory_Id nvarchar(20) code "M1", MainCategory_Name
/// nvarchar(100), MainCategory_Image image, AllowDiscount 'Y'/'N'). There is no trigger: legacy copied the row to
/// MainCategory_Log itself before each update, and so does this. ImagePath is never written.
/// </summary>
public class MainCategoryRepository : IMainCategoryRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public MainCategoryRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // LoadMainCategory: Select MainCategory_Id, MainCategory_Name, COALESCE(AllowDiscount,'N') ... Order By ID DESC.
    public async Task<List<MainCategoryDto>> GetAllAsync()
    {
        const string sql = @"
SELECT m.ID AS Id, LTRIM(RTRIM(ISNULL(m.MainCategory_Id, ''))) AS Code, ISNULL(m.MainCategory_Name, '') AS Name,
       CAST(CASE WHEN ISNULL(m.AllowDiscount, 'N') = 'Y' THEN 1 ELSE 0 END AS bit) AS AllowDiscount,
       CAST(CASE WHEN DATALENGTH(m.MainCategory_Image) > 0 THEN 1 ELSE 0 END AS bit) AS HasImage,
       (SELECT COUNT(*) FROM dbo.Category c WHERE c.MainCategory_Id = m.MainCategory_Id) AS CategoryCount
FROM dbo.MainCategory m
ORDER BY m.ID DESC";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<MainCategoryDto>(sql)).ToList();
    }

    /// <summary>
    /// btnSave_Click (Save). The code is "M" + the next number, as legacy's GenerateMainCategoryId; legacy read
    /// the newest row's code only, here the highest numeric one is used so a code is never given twice.
    /// </summary>
    public async Task<(SetupSaveStatus Status, int Id, string Code)> InsertAsync(string name, bool allowDiscount, byte[]? image)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF EXISTS (SELECT 1 FROM dbo.MainCategory WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(MainCategory_Name)) = @Name)
BEGIN ROLLBACK; SELECT 1 AS Status, 0 AS Id, '' AS Code; RETURN; END

DECLARE @Next int = 1 + ISNULL((
    SELECT MAX(CASE WHEN LEN(x.Num) BETWEEN 1 AND 9 AND x.Num NOT LIKE '%[^0-9]%' THEN CAST(x.Num AS int) END)
    FROM (SELECT SUBSTRING(LTRIM(RTRIM(MainCategory_Id)), 2, 20) AS Num
          FROM dbo.MainCategory WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(MainCategory_Id) LIKE 'M%') x), 0);
DECLARE @Code nvarchar(20) = N'M' + CAST(@Next AS nvarchar(10));

INSERT INTO dbo.MainCategory (MainCategory_Id, MainCategory_Name, MainCategory_Image, AllowDiscount)
VALUES (@Code, @Name, @Image, @AllowDiscount);
DECLARE @Id int = CAST(SCOPE_IDENTITY() AS int);
COMMIT;
SELECT 0 AS Status, @Id AS Id, @Code AS Code;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id, string Code)>(sql, Params(name, allowDiscount, image));
        return ((SetupSaveStatus)row.Status, row.Id, row.Code);
    }

    /// <summary>
    /// btnSave_Click (Update): insert into MainCategory_Log select ... from MainCategory, then update the name, the
    /// discount flag and, when one was chosen, the image (legacy skipped the discount flag when an image was chosen).
    /// </summary>
    public async Task<SetupSaveStatus> UpdateAsync(int id, string name, bool allowDiscount, byte[]? image)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.MainCategory WITH (UPDLOCK, HOLDLOCK) WHERE ID = @Id)
BEGIN ROLLBACK; SELECT 2; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.MainCategory WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(MainCategory_Name)) = @Name AND ID <> @Id)
BEGIN ROLLBACK; SELECT 1; RETURN; END

IF OBJECT_ID('dbo.MainCategory_Log', 'U') IS NOT NULL
    INSERT INTO dbo.MainCategory_Log (ID, MainCategory_Id, MainCategory_Name, MainCategory_Image, AllowDiscount)
    SELECT ID, MainCategory_Id, MainCategory_Name, MainCategory_Image, AllowDiscount FROM dbo.MainCategory WHERE ID = @Id;

UPDATE dbo.MainCategory
SET MainCategory_Name = @Name, AllowDiscount = @AllowDiscount,
    MainCategory_Image = CASE WHEN @HasImage = 1 THEN @Image ELSE MainCategory_Image END
WHERE ID = @Id;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        var p = Params(name, allowDiscount, image);
        p.Add("Id", id);
        return (SetupSaveStatus)await db.QuerySingleAsync<int>(sql, p);
    }

    public async Task<byte[]?> GetImageAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<byte[]?>("SELECT MainCategory_Image FROM dbo.MainCategory WHERE ID = @Id", new { Id = id });
    }

    private static DynamicParameters Params(string name, bool allowDiscount, byte[]? image)
    {
        var p = new DynamicParameters();
        p.Add("Name", name, DbType.String, size: CategorySetupRules.NameMax);
        p.Add("AllowDiscount", allowDiscount ? "Y" : "N", DbType.String, size: 2);
        p.Add("Image", image, DbType.Binary, size: -1);
        p.Add("HasImage", image is { Length: > 0 });
        return p;
    }
}

/// <summary>
/// Legacy AddCategory: Category (ID identity, Category_Id nvarchar(100) code "C1" that Items.Item_CategoryId
/// nchar(20) holds, Category_Name nvarchar(100), Category_Image image, CategoryVAT money, ServiceCharge
/// decimal(18,2)). The hidden take-away and granton columns get legacy's insert values and are never updated;
/// ImagePath and CategoryWiseServiceCharge are never written. Legacy's Category_Log copy is commented out.
/// </summary>
public class CategoryRepository : ICategoryRepository
{
    /// <summary>What refers to a category code. Tables missing from a database are skipped.</summary>
    private static readonly TableReference[] References =
    {
        new("Items", "Item_CategoryId", "items", IsText: true),
        new("ItemsOptions", "Category_Id", "item options", IsText: true),
        new("Sale", "CategoryId", "sale lines", IsText: true),
        new("TempSaleItem", "CategoryId", "unsaved sale lines", IsText: true),
        new("TempHoldDelete", "CategoryId", "held sale lines", IsText: true),
        new("ItemModifierSale", "CategoryId", "modifier sales", IsText: true),
        new("ModifierStock", "CategoryId", "modifier stock rows", IsText: true),
        new("CookInstructionInvoice", "Item_CategoryId", "cooking instructions", IsText: true),
        new("BannerSetup", "CategoryId", "banners", IsText: true),
        new("mem_ActiveRestaurantCategories", "CategoryId", "member app category settings", IsText: true),
    };

    private readonly IDbConnectionFactory _connectionFactory;

    public CategoryRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // LoadCategory: Select MainCategory_Id, Category_Id, Category_Name, CategoryVAT, ServiceCharge from Category Order By Category_Name.
    public async Task<List<CategoryDto>> GetAllAsync()
    {
        const string sql = @"
SELECT c.ID AS Id, LTRIM(RTRIM(c.Category_Id)) AS Code, ISNULL(c.Category_Name, '') AS Name,
       LTRIM(RTRIM(ISNULL(c.MainCategory_Id, ''))) AS MainCategoryCode, ISNULL(m.MainCategory_Name, '') AS MainCategoryName,
       ISNULL(c.CategoryVAT, 0) AS Vat, ISNULL(c.ServiceCharge, 0) AS ServiceCharge,
       CAST(CASE WHEN DATALENGTH(c.Category_Image) > 0 THEN 1 ELSE 0 END AS bit) AS HasImage,
       (SELECT COUNT(*) FROM dbo.Items i WHERE i.Item_CategoryId = c.Category_Id) AS ItemCount
FROM dbo.Category c
OUTER APPLY (SELECT TOP (1) x.MainCategory_Name FROM dbo.MainCategory x WHERE x.MainCategory_Id = c.MainCategory_Id ORDER BY x.ID) m
ORDER BY c.Category_Name, c.ID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<CategoryDto>(sql)).ToList();
    }

    // LoadMainCategory: SELECT DISTINCT MainCategory_Id, MainCategory_Name From MainCategory ORDER BY MainCategory_Name.
    public async Task<List<CategoryMainOptionDto>> GetMainCategoriesAsync()
    {
        const string sql = @"
SELECT LTRIM(RTRIM(MainCategory_Id)) AS Code, ISNULL(MIN(MainCategory_Name), '') AS Name
FROM dbo.MainCategory
WHERE LTRIM(RTRIM(ISNULL(MainCategory_Id, ''))) <> ''
GROUP BY LTRIM(RTRIM(MainCategory_Id))
ORDER BY 2, 1";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<CategoryMainOptionDto>(sql)).ToList();
    }

    /// <summary>
    /// btnSave_Click (Save): "C" + the next number, as legacy's GenerateCategoryId (which read the newest row's code;
    /// the highest numeric one is used here). AllowTakeAway '0', TakeAwayCharge 0, AllowTakeGranton '0' as legacy's
    /// hidden controls sent them.
    /// </summary>
    public async Task<(CategorySaveStatus Status, int Id, string Code)> InsertAsync(CategoryDto category, byte[]? image)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.MainCategory WITH (HOLDLOCK) WHERE MainCategory_Id = @MainCategoryCode)
BEGIN ROLLBACK; SELECT 3 AS Status, 0 AS Id, '' AS Code; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.Category WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(Category_Name)) = @Name)
BEGIN ROLLBACK; SELECT 1 AS Status, 0 AS Id, '' AS Code; RETURN; END

DECLARE @Next int = 1 + ISNULL((
    SELECT MAX(CASE WHEN LEN(x.Num) BETWEEN 1 AND 9 AND x.Num NOT LIKE '%[^0-9]%' THEN CAST(x.Num AS int) END)
    FROM (SELECT SUBSTRING(LTRIM(RTRIM(Category_Id)), 2, 100) AS Num
          FROM dbo.Category WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(Category_Id) LIKE 'C%') x), 0);
DECLARE @Code nvarchar(100) = N'C' + CAST(@Next AS nvarchar(10));

INSERT INTO dbo.Category (MainCategory_Id, Category_Id, Category_Name, Category_Image, CategoryVAT,
                          AllowTakeAway, TakeAwayCharge, AllowTakeGranton, ServiceCharge)
VALUES (@MainCategoryCode, @Code, @Name, @Image, @Vat, '0', 0, '0', @ServiceCharge);
DECLARE @Id int = CAST(SCOPE_IDENTITY() AS int);
COMMIT;
SELECT 0 AS Status, @Id AS Id, @Code AS Code;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id, string Code)>(sql, Params(category, image));
        return ((CategorySaveStatus)row.Status, row.Id, row.Code);
    }

    /// <summary>
    /// btnSave_Click (Update): main category, name, VAT, service charge and, when one was chosen, the image.
    /// Legacy also rewrote the hidden take-away columns from its hidden controls; those are left as they are.
    /// </summary>
    public async Task<CategorySaveStatus> UpdateAsync(CategoryDto category, byte[]? image)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.Category WITH (UPDLOCK, HOLDLOCK) WHERE ID = @Id)
BEGIN ROLLBACK; SELECT 2; RETURN; END
IF NOT EXISTS (SELECT 1 FROM dbo.MainCategory WITH (HOLDLOCK) WHERE MainCategory_Id = @MainCategoryCode)
BEGIN ROLLBACK; SELECT 3; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.Category WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(Category_Name)) = @Name AND ID <> @Id)
BEGIN ROLLBACK; SELECT 1; RETURN; END

UPDATE dbo.Category
SET MainCategory_Id = @MainCategoryCode, Category_Name = @Name, CategoryVAT = @Vat, ServiceCharge = @ServiceCharge,
    Category_Image = CASE WHEN @HasImage = 1 THEN @Image ELSE Category_Image END
WHERE ID = @Id;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        return (CategorySaveStatus)await db.QuerySingleAsync<int>(sql, Params(category, image));
    }

    public async Task<byte[]?> GetImageAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<byte[]?>("SELECT Category_Image FROM dbo.Category WHERE ID = @Id", new { Id = id });
    }

    public async Task<(string Code, string Name)?> GetCodeAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QueryFirstOrDefaultAsync<(string Code, string Name)?>(
            "SELECT LTRIM(RTRIM(Category_Id)) AS Code, ISNULL(Category_Name, '') AS Name FROM dbo.Category WHERE ID = @Id", new { Id = id });
        return row;
    }

    public async Task<List<UsageCount>> GetUsageAsync(string code)
    {
        using var db = _connectionFactory.CreateConnection();
        return await SetupSql.CountReferencesAsync(db, References, code);
    }

    // btnDelete_Click: delete from Category where Category_Id = code (by ID here).
    public async Task<bool> DeleteAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync("DELETE FROM dbo.Category WHERE ID = @Id", new { Id = id }) > 0;
    }

    private static DynamicParameters Params(CategoryDto category, byte[]? image)
    {
        var p = new DynamicParameters();
        p.Add("Id", category.Id);
        p.Add("MainCategoryCode", category.MainCategoryCode, DbType.String, size: 20);
        p.Add("Name", category.Name, DbType.String, size: CategorySetupRules.NameMax);
        p.Add("Vat", category.Vat, DbType.Decimal, precision: 19, scale: 4);
        p.Add("ServiceCharge", category.ServiceCharge, DbType.Decimal, precision: 18, scale: 2);
        p.Add("Image", image, DbType.Binary, size: -1);
        p.Add("HasImage", image is { Length: > 0 });
        return p;
    }
}

/// <summary>
/// Legacy frmBrandSetup / BrandRepository: Brand (BrandId decimal(18,0), no identity; BrandName, BrandCountry,
/// CreateBy nvarchar(100); CreateDate default getdate()). Its trigger save_to_log copies every insert, update and
/// delete to Brand_Log with CreateBy, which legacy's update set to the user making the change (kept so).
/// </summary>
public class BrandRepository : IBrandRepository
{
    private static readonly TableReference[] References =
    {
        new("Items", "BrandId", "items"),
    };

    private readonly IDbConnectionFactory _connectionFactory;

    public BrandRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // SelectAll: SELECT * FROM BRAND.
    public async Task<List<BrandDto>> GetAllAsync()
    {
        const string sql = @"
SELECT CAST(b.BrandId AS int) AS Id, ISNULL(b.BrandName, '') AS Name, ISNULL(b.BrandCountry, '') AS Country,
       (SELECT COUNT(*) FROM dbo.Items i WHERE i.BrandId = b.BrandId) AS ItemCount
FROM dbo.Brand b
ORDER BY b.BrandId";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<BrandDto>(sql)).ToList();
    }

    // Save: BrandId = GetMaxId("BrandId", "Brand"), then Insert Into Brand (BrandId, BrandName, BrandCountry, CreateBy).
    public async Task<(SetupSaveStatus Status, int Id)> InsertAsync(string name, string country, string userId)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF EXISTS (SELECT 1 FROM dbo.Brand WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(BrandName)) = @Name)
BEGIN ROLLBACK; SELECT 1 AS Status, 0 AS Id; RETURN; END
DECLARE @Id decimal(18, 0) = 1 + ISNULL((SELECT MAX(BrandId) FROM dbo.Brand WITH (UPDLOCK, HOLDLOCK)), 0);
INSERT INTO dbo.Brand (BrandId, BrandName, BrandCountry, CreateBy) VALUES (@Id, @Name, @Country, @UserId);
COMMIT;
SELECT 0 AS Status, CAST(@Id AS int) AS Id;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id)>(sql, new { Name = name, Country = country, UserId = userId });
        return ((SetupSaveStatus)row.Status, row.Id);
    }

    // Update: Update Brand set BrandName, BrandCountry, CreateBy = the user where BrandId.
    public async Task<SetupSaveStatus> UpdateAsync(int id, string name, string country, string userId)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.Brand WITH (UPDLOCK, HOLDLOCK) WHERE BrandId = @Id)
BEGIN ROLLBACK; SELECT 2; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.Brand WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(BrandName)) = @Name AND BrandId <> @Id)
BEGIN ROLLBACK; SELECT 1; RETURN; END
UPDATE dbo.Brand SET BrandName = @Name, BrandCountry = @Country, CreateBy = @UserId WHERE BrandId = @Id;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        return (SetupSaveStatus)await db.QuerySingleAsync<int>(sql, new { Id = id, Name = name, Country = country, UserId = userId });
    }

    public async Task<string?> GetNameAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<string?>("SELECT ISNULL(BrandName, '') FROM dbo.Brand WHERE BrandId = @Id", new { Id = id });
    }

    public async Task<List<UsageCount>> GetUsageAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await SetupSql.CountReferencesAsync(db, References, id);
    }

    // Delete: Delete from Brand where BrandId.
    public async Task<bool> DeleteAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync("DELETE FROM dbo.Brand WHERE BrandId = @Id", new { Id = id }) > 0;
    }
}
