using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy frmOptionsManagement (Options) and frmAddonsSetup (AddonsSetup). Their triggers trg_Options_Log and
/// trg_AddonsSetup_Log copy every update and delete to Options_Log / AddonsSetup_Log. Options.CostPrice, which the
/// form hides, is set to 0 on insert as legacy and never changed by an update.
/// </summary>
// The live database runs at compatibility level 100: no TRY_CAST, OPENJSON or IIF here.
public class OptionAddonRepository : IOptionAddonRepository
{
    /// <summary>What refers to an option by OptionsID (text). Tables missing from a database are skipped.</summary>
    private static readonly TableReference[] OptionReferences =
    {
        new("ItemsOptions", "OptionsID", "item options", IsText: true),
        new("OptionsRecipe", "OptionsID", "recipe lines", IsText: true),
        new("OptionsStock", "OptionsID", "stock rows", IsText: true),
        new("OptionsReceiveChallan", "OptionsID", "receive rows", IsText: true),
        new("Sale", "OptionsID", "sale lines", IsText: true),
        new("SaleRawMaterial", "OptionsID", "sale consumption rows", IsText: true),
        new("SaleRawMaterialPreProduction", "OptionsID", "pre-production consumption rows", IsText: true),
        new("TempSales", "OptionsID", "open order lines", IsText: true),
        new("TempHoldSales", "OptionsID", "held order lines", IsText: true),
        new("TempSalesPrint", "OptionsID", "unprinted order lines", IsText: true),
        new("TempSalesVoid", "OptionsID", "unsaved void lines", IsText: true),
    };

    /// <summary>What refers to an add-on by AddonsID (text).</summary>
    private static readonly TableReference[] AddonReferences =
    {
        new("AddonsRecipe", "AddonsID", "recipe lines", IsText: true),
        new("Sale", "AddonsID", "sale lines", IsText: true),
        new("SaleRawMaterial", "AddonsID", "sale consumption rows", IsText: true),
        new("SaleRawMaterialPreProduction", "AddonsID", "pre-production consumption rows", IsText: true),
        new("TempSales", "AddonsID", "open order lines", IsText: true),
        new("TempHoldSales", "AddonsID", "held order lines", IsText: true),
        new("TempSalesPrint", "AddonsID", "unprinted order lines", IsText: true),
        new("TempSalesVoid", "AddonsID", "unsaved void lines", IsText: true),
    };

    private readonly IDbConnectionFactory _connectionFactory;

    public OptionAddonRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    /// <summary>Reload + dgvList_CellDoubleClick in one read: every column the form shows, by name.</summary>
    public async Task<List<OptionAddonDto>> GetAllAsync(OptionAddonKind kind)
    {
        var sql = kind == OptionAddonKind.Option
            ? @"
SELECT LTRIM(RTRIM(o.OptionsID)) AS Id, ISNULL(o.OptionsName, '') AS Name, ISNULL(o.OptionsNameInvoice, '') AS NameInvoice,
       ISNULL(o.RegularPrice, 0) AS Price, ISNULL(o.HHPrice, 0) AS HhPrice, ISNULL(o.ShotValue, 0) AS ShotValue,
       o.KitchenID AS KitchenId, ISNULL(d.DepartmentName, '') AS KitchenName,
       ISNULL(o.Vat, 0) AS VatPercent, ISNULL(o.SD, 0) AS SdPercent, ISNULL(o.ProfitPercent, 0) AS ProfitPercent,
       CAST(ISNULL(o.IsInventory, 0) AS bit) AS IsInventory
FROM dbo.Options o
LEFT JOIN dbo.Department d ON d.ID = o.KitchenID
ORDER BY o.OptionsName, o.OptionsID"
            : @"
SELECT LTRIM(RTRIM(a.AddonsID)) AS Id, ISNULL(a.AddonsName, '') AS Name, N'' AS NameInvoice,
       ISNULL(a.AddonsPrice, 0) AS Price, CAST(0 AS decimal(18,2)) AS HhPrice, CAST(0 AS decimal(18,2)) AS ShotValue,
       a.KitchenID AS KitchenId, ISNULL(d.DepartmentName, '') AS KitchenName,
       ISNULL(a.Vat, 0) AS VatPercent, ISNULL(a.SD, 0) AS SdPercent, ISNULL(a.ProfitPercent, 0) AS ProfitPercent,
       CAST(ISNULL(a.IsInventory, 0) AS bit) AS IsInventory
FROM dbo.AddonsSetup a
LEFT JOIN dbo.Department d ON d.ID = a.KitchenID
ORDER BY a.AddonsName, a.AddonsID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<OptionAddonDto>(sql)).ToList();
    }

    // CLDepartment.BindCombo: every Department ("Select" first, added by the page).
    public async Task<List<SetupOptionDto>> GetKitchensAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<SetupOptionDto>(
            "SELECT ID AS Id, ISNULL(DepartmentName, '') AS Name FROM dbo.Department ORDER BY DepartmentName, ID")).ToList();
    }

    /// <summary>
    /// btnSave_Click, Save or Update, in one transaction with the duplicate-name check. A new code is the prefix and
    /// the next number after the highest one in use (legacy GetMaxId: "O" + 3 digits, "A" + 4 digits); when the
    /// column has no room for the next number, nothing is saved. UpdateDate is the day only, as legacy.
    /// </summary>
    public async Task<(OptionAddonSaveStatus Status, string Id)> SaveAsync(OptionAddonKind kind, OptionAddonDto row, string userId)
    {
        var sql = kind == OptionAddonKind.Option ? OptionSaveSql : AddonSaveSql;
        using var db = _connectionFactory.CreateConnection();
        var result = await db.QuerySingleAsync<(int Status, string Id)>(sql, new
        {
            Id = row.Id ?? string.Empty,
            row.Name,
            row.NameInvoice,
            row.Price,
            row.HhPrice,
            row.ShotValue,
            row.KitchenId,
            row.VatPercent,
            row.SdPercent,
            row.ProfitPercent,
            row.IsInventory,
            UserId = userId,
        });
        return ((OptionAddonSaveStatus)result.Status, result.Id ?? string.Empty);
    }

    private const string OptionSaveSql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
DECLARE @Code nvarchar(5) = @Id;
IF @Code <> N''
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.Options WITH (UPDLOCK, HOLDLOCK) WHERE OptionsID = @Code)
    BEGIN ROLLBACK; SELECT 2 AS Status, N'' AS Id; RETURN; END
END
IF EXISTS (SELECT 1 FROM dbo.Options WITH (UPDLOCK, HOLDLOCK)
           WHERE LTRIM(RTRIM(OptionsName)) = @Name AND OptionsID <> @Code)
BEGIN ROLLBACK; SELECT 1 AS Status, N'' AS Id; RETURN; END
IF NOT EXISTS (SELECT 1 FROM dbo.Department WITH (HOLDLOCK) WHERE ID = @KitchenId)
BEGIN ROLLBACK; SELECT 3 AS Status, N'' AS Id; RETURN; END

DECLARE @Today date = CAST(GETDATE() AS date);
IF @Code <> N''
    UPDATE dbo.Options
    SET OptionsName = @Name, OptionsNameInvoice = @NameInvoice, RegularPrice = @Price, HHPrice = @HhPrice,
        KitchenID = @KitchenId, UpdateBy = @UserId, UpdateDate = @Today, ShotValue = @ShotValue,
        IsInventory = @IsInventory, Vat = @VatPercent, SD = @SdPercent, ProfitPercent = @ProfitPercent
    WHERE OptionsID = @Code;
ELSE
BEGIN
    DECLARE @Next int = 1 + ISNULL((
        SELECT MAX(CAST(RIGHT(OptionsID, 3) AS int)) FROM dbo.Options WITH (UPDLOCK, HOLDLOCK)
        WHERE RIGHT(OptionsID, 3) NOT LIKE '%[^0-9]%' AND LEN(RIGHT(OptionsID, 3)) = 3), 0);
    IF @Next > 999
    BEGIN ROLLBACK; SELECT 4 AS Status, N'' AS Id; RETURN; END
    SET @Code = N'O' + RIGHT(N'000' + CAST(@Next AS nvarchar(3)), 3);
    INSERT INTO dbo.Options (OptionsID, OptionsName, RegularPrice, HHPrice, KitchenID, UpdateBy, UpdateDate, ShotValue,
                             CostPrice, IsInventory, Vat, SD, ProfitPercent, OptionsNameInvoice)
    VALUES (@Code, @Name, @Price, @HhPrice, @KitchenId, @UserId, @Today, @ShotValue,
            0, @IsInventory, @VatPercent, @SdPercent, @ProfitPercent, @NameInvoice);
END
COMMIT;
SELECT 0 AS Status, @Code AS Id;";

    private const string AddonSaveSql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
DECLARE @Code nvarchar(5) = @Id;
IF @Code <> N''
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.AddonsSetup WITH (UPDLOCK, HOLDLOCK) WHERE AddonsID = @Code)
    BEGIN ROLLBACK; SELECT 2 AS Status, N'' AS Id; RETURN; END
END
IF EXISTS (SELECT 1 FROM dbo.AddonsSetup WITH (UPDLOCK, HOLDLOCK)
           WHERE LTRIM(RTRIM(AddonsName)) = @Name AND AddonsID <> @Code)
BEGIN ROLLBACK; SELECT 1 AS Status, N'' AS Id; RETURN; END
IF NOT EXISTS (SELECT 1 FROM dbo.Department WITH (HOLDLOCK) WHERE ID = @KitchenId)
BEGIN ROLLBACK; SELECT 3 AS Status, N'' AS Id; RETURN; END

DECLARE @Today date = CAST(GETDATE() AS date);
IF @Code <> N''
    UPDATE dbo.AddonsSetup
    SET AddonsName = @Name, AddonsPrice = @Price, UpdateBy = @UserId, UpdateDate = @Today, IsInventory = @IsInventory,
        ProfitPercent = @ProfitPercent, Vat = @VatPercent, SD = @SdPercent, KitchenID = @KitchenId
    WHERE AddonsID = @Code;
ELSE
BEGIN
    DECLARE @Next int = 1 + ISNULL((
        SELECT MAX(CAST(RIGHT(AddonsID, 4) AS int)) FROM dbo.AddonsSetup WITH (UPDLOCK, HOLDLOCK)
        WHERE RIGHT(AddonsID, 4) NOT LIKE '%[^0-9]%' AND LEN(RIGHT(AddonsID, 4)) = 4), 0);
    IF @Next > 9999
    BEGIN ROLLBACK; SELECT 4 AS Status, N'' AS Id; RETURN; END
    SET @Code = N'A' + RIGHT(N'0000' + CAST(@Next AS nvarchar(4)), 4);
    INSERT INTO dbo.AddonsSetup (AddonsID, AddonsName, AddonsPrice, UpdateBy, UpdateDate, IsInventory, ProfitPercent, Vat, SD, KitchenID)
    VALUES (@Code, @Name, @Price, @UserId, @Today, @IsInventory, @ProfitPercent, @VatPercent, @SdPercent, @KitchenId);
END
COMMIT;
SELECT 0 AS Status, @Code AS Id;";

    public async Task<string?> GetNameAsync(OptionAddonKind kind, string id)
    {
        var sql = kind == OptionAddonKind.Option
            ? "SELECT ISNULL(OptionsName, '') FROM dbo.Options WHERE OptionsID = @Id"
            : "SELECT ISNULL(AddonsName, '') FROM dbo.AddonsSetup WHERE AddonsID = @Id";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<string>(sql, new { Id = id })).FirstOrDefault();
    }

    public async Task<List<UsageCount>> GetUsageAsync(OptionAddonKind kind, string id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await SetupSql.CountReferencesAsync(db, kind == OptionAddonKind.Option ? OptionReferences : AddonReferences, id);
    }

    // btnDelete_Click. Legacy's option delete ran "delete from ItemsOptions" (after checking it had no rows), so it
    // never removed the option; this deletes the option itself.
    public async Task<bool> DeleteAsync(OptionAddonKind kind, string id)
    {
        var sql = kind == OptionAddonKind.Option
            ? "DELETE FROM dbo.Options WHERE OptionsID = @Id"
            : "DELETE FROM dbo.AddonsSetup WHERE AddonsID = @Id";
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync(sql, new { Id = id }) > 0;
    }
}
