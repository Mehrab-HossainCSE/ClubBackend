using System.Data;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy frmExcelDataUpload's inserts, one transaction per sheet (legacy ran each sheet's queries as one batch too).
/// Columns legacy left NULL that every live row holds a value in (VAT, SD, profit, brand...) are written as 0 / 'N',
/// as the setup pages write them for an empty field. Dates are the day only, as legacy wrote them.
/// </summary>
// The live database runs at compatibility level 100: no TRY_CAST, OPENJSON or IIF here.
public class ItemExcelRepository : IItemExcelRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public ItemExcelRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<ItemExcelContext> GetContextAsync()
    {
        const string sql = @"
SELECT LTRIM(RTRIM(Category_Id)) AS Id, LTRIM(RTRIM(ISNULL(Category_Name, ''))) AS Name FROM dbo.Category;
SELECT ID AS Id, LTRIM(RTRIM(ISNULL(DepartmentName, ''))) AS Name FROM dbo.Department;
SELECT LTRIM(RTRIM(Item_id)) AS Id, LTRIM(RTRIM(ISNULL(Item_CategoryId, ''))) AS CategoryId, LTRIM(RTRIM(ISNULL(Item_name, ''))) AS Name FROM dbo.Items;
SELECT LTRIM(RTRIM(AddonsID)) AS Id, LTRIM(RTRIM(ISNULL(AddonsName, ''))) AS Name FROM dbo.AddonsSetup;
SELECT LTRIM(RTRIM(OptionsID)) AS Id, LTRIM(RTRIM(ISNULL(OptionsName, ''))) AS Name FROM dbo.Options;
SELECT DISTINCT LTRIM(RTRIM(GroupName)) FROM dbo.ItemsOptions WHERE GroupName IS NOT NULL;";

        using var db = _connectionFactory.CreateConnection();
        using var grid = await db.QueryMultipleAsync(sql);
        var context = new ItemExcelContext();

        foreach (var (id, name) in await grid.ReadAsync<(string Id, string Name)>())
        {
            context.CategoryIds.Add(id);
            context.CategoryNames.Add(name);
        }
        foreach (var (id, name) in await grid.ReadAsync<(int Id, string Name)>())
        {
            context.KitchenIds.Add(id);
            context.KitchenNames.Add(name);
        }
        foreach (var (id, categoryId, name) in await grid.ReadAsync<(string Id, string CategoryId, string Name)>())
        {
            context.ItemCategories.TryAdd(id, categoryId);
            context.ItemNames.Add(name);
        }
        foreach (var (id, name) in await grid.ReadAsync<(string Id, string Name)>())
        {
            context.AddonIds.Add(id);
            context.AddonNames.Add(name);
        }
        foreach (var (id, name) in await grid.ReadAsync<(string Id, string Name)>())
        {
            context.OptionIds.Add(id);
            context.OptionNames.Add(name);
        }
        foreach (var group in await grid.ReadAsync<string>())
        {
            context.OptionGroups.Add(group);
        }
        return context;
    }

    /// <summary>
    /// AddExcelDataForCategory. Legacy wrote main category 'M1' and AllowTakeAway 'N'; here the main category is the
    /// database's first (the live one is M1), and AllowTakeAway / AllowTakeGranton are '0', as the Category form writes.
    /// </summary>
    public Task InsertCategoriesAsync(IReadOnlyList<ExcelCategoryLine> lines) => InTransactionAsync(async (db, tx) =>
    {
        var main = await db.ExecuteScalarAsync<string?>(
            "SELECT TOP (1) LTRIM(RTRIM(MainCategory_Id)) FROM dbo.MainCategory ORDER BY ID", transaction: tx) ?? "M1";
        await db.ExecuteAsync(@"
INSERT INTO dbo.Category (MainCategory_Id, Category_Id, Category_Name, CategoryVAT, AllowTakeAway, TakeAwayCharge, AllowTakeGranton, ServiceCharge)
VALUES (@Main, @Id, @Name, 0, N'0', 0, N'0', 0)",
            lines.Select(l => new { Main = main, l.Id, l.Name }), tx);
    });

    /// <summary>AddExcelDataForKitchen: the printer stays empty, to be set in Kitchen Management.</summary>
    public Task InsertKitchensAsync(IReadOnlyList<ExcelKitchenLine> lines, string userId) => InTransactionAsync((db, tx) =>
        db.ExecuteAsync(@"
INSERT INTO dbo.Department (ID, DepartmentName, CreatedBy, CreatedDate, PrinterName)
VALUES (@Id, @Name, @UserId, CAST(GETDATE() AS date), N'')",
            lines.Select(l => new { l.Id, l.Name, UserId = userId }), tx));

    /// <summary>AddExcelDataForOptions: CostPrice 0 as legacy; VAT, SD, profit 0 and not an inventory option.</summary>
    public Task InsertOptionsAsync(IReadOnlyList<ExcelOptionLine> lines, string userId) => InTransactionAsync((db, tx) =>
        db.ExecuteAsync(@"
INSERT INTO dbo.Options (OptionsID, OptionsName, OptionsNameInvoice, RegularPrice, HHPrice, KitchenID, UpdateBy, UpdateDate,
                         ShotValue, CostPrice, IsInventory, Vat, SD, ProfitPercent)
VALUES (@Id, @Name, N'', @Price, @HhPrice, @KitchenId, @UserId, CAST(GETDATE() AS date), @ShotValue, 0, 0, 0, 0, 0)",
            lines.Select(l => new { l.Id, l.Name, l.Price, l.HhPrice, l.KitchenId, UserId = userId, l.ShotValue }), tx));

    /// <summary>AddExcelDataForAddons: the sheet has no kitchen, so KitchenID stays empty as legacy left it.</summary>
    public Task InsertAddonsAsync(IReadOnlyList<ExcelAddonLine> lines, string userId) => InTransactionAsync((db, tx) =>
        db.ExecuteAsync(@"
INSERT INTO dbo.AddonsSetup (AddonsID, AddonsName, AddonsPrice, UpdateBy, UpdateDate, IsInventory, ProfitPercent, Vat, SD)
VALUES (@Id, @Name, @Price, @UserId, CAST(GETDATE() AS date), 0, 0, 0, 0)",
            lines.Select(l => new { l.Id, l.Name, l.Price, UserId = userId }), tx));

    /// <summary>
    /// AddExcelDataForItems: CPU 0, no discount, no printer, not inventory, active, as legacy. Item name 2 is empty,
    /// VAT, SD, profit and brand 0 and not pre-production, as Item setup saves empty fields; CreatedBy is the user.
    /// </summary>
    public Task InsertItemsAsync(IReadOnlyList<ExcelItemLine> lines, string userId) => InTransactionAsync((db, tx) =>
        db.ExecuteAsync(@"
INSERT INTO dbo.Items (Item_CategoryId, Item_id, Item_name, Item_name_invoice, Item_RegularPrice, Item_HHPrice, CPU, Department,
                       DiscAplicable, CreatedDate, PrinterName, IsOptionsAvailable, IsInventory, IsOptionsPrice, HHApplicable,
                       IsActive, BrandId, VatPercent, SDPercent, ProfitPercent, isPreProductionItem, CreatedBy)
VALUES (@CategoryId, @ItemId, @Name, N'', @Price, @HhPrice, 0, @Kitchen,
        N'N', CAST(GETDATE() AS date), N'', @OptionsAvailable, N'N', @OptionsPrice, @HhApplicable,
        N'Y', 0, 0, 0, 0, N'N', @UserId)",
            lines.Select(l => new
            {
                l.CategoryId,
                l.ItemId,
                Name = new DbString { Value = l.Name, IsAnsi = true, Length = ItemRules.NameMax },
                l.Price,
                l.HhPrice,
                Kitchen = l.KitchenId.ToString(),
                l.OptionsAvailable,
                l.OptionsPrice,
                l.HhApplicable,
                UserId = userId,
            }), tx));

    /// <summary>AddExcelDataForItemsOptions: the category is the item's.</summary>
    public Task InsertItemOptionsAsync(IReadOnlyList<ExcelItemOptionLine> lines, string userId) => InTransactionAsync((db, tx) =>
        db.ExecuteAsync(@"
INSERT INTO dbo.ItemsOptions (Category_Id, Item_id, OptionsID, MinOption, MaxOption, GroupName, UpdateBy, UpdateDate)
SELECT TOP (1) Item_CategoryId, @ItemId, @OptionId, @MinOption, @MaxOption, @GroupName, @UserId, CAST(GETDATE() AS date)
FROM dbo.Items WHERE Item_id = @ItemId",
            lines.Select(l => new { l.ItemId, l.OptionId, l.MinOption, l.MaxOption, l.GroupName, UserId = userId }), tx));

    private async Task InTransactionAsync(Func<IDbConnection, IDbTransaction, Task> work)
    {
        using var db = _connectionFactory.CreateConnection();
        db.Open();
        using var tx = db.BeginTransaction();
        await work(db, tx);
        tx.Commit();
    }
}
