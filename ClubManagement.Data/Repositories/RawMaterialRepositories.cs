using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>Legacy RawMeterialGroupManagement: RawMeterialGroup (ID identity, GroupID nvarchar(10) code, GroupName nvarchar(50)).</summary>
public class RawMaterialGroupRepository : IRawMaterialGroupRepository
{
    /// <summary>What refers to a group id (RawMeterial.GroupID has a foreign key to RawMeterialGroup.ID).</summary>
    private static readonly TableReference[] References =
    {
        new("RawMeterial", "GroupID", "raw materials"),
    };

    private readonly IDbConnectionFactory _connectionFactory;

    public RawMaterialGroupRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // GetAllRawMeterials: SELECT GroupID, GroupName FROM RawMeterialGroup (plus the id and how many raw materials use it).
    public async Task<List<RawMaterialGroupDto>> GetAllAsync()
    {
        const string sql = @"
SELECT g.ID AS Id, ISNULL(g.GroupID, '') AS Code, ISNULL(g.GroupName, '') AS Name,
       (SELECT COUNT(*) FROM dbo.RawMeterial r WHERE r.GroupID = g.ID) AS RawMaterialCount
FROM dbo.RawMeterialGroup g
ORDER BY g.ID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<RawMaterialGroupDto>(sql)).ToList();
    }

    /// <summary>
    /// btnSave_Click (Save): the code is the next number after the highest numeric code, at least three digits
    /// ("006" after "005"), as legacy's GetGroupCode. Legacy read the code of the newest row and failed on a
    /// non-numeric one; codes that are not numbers are skipped here.
    /// </summary>
    public async Task<(SetupSaveStatus Status, int Id, string Code)> InsertAsync(string name)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF EXISTS (SELECT 1 FROM dbo.RawMeterialGroup WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(GroupName)) = @Name)
BEGIN ROLLBACK; SELECT 1 AS Status, 0 AS Id, '' AS Code; RETURN; END

DECLARE @Next int = 1 + ISNULL((
    SELECT MAX(CAST(LTRIM(RTRIM(GroupID)) AS int)) FROM dbo.RawMeterialGroup WITH (UPDLOCK, HOLDLOCK)
    WHERE LTRIM(RTRIM(GroupID)) <> '' AND LTRIM(RTRIM(GroupID)) NOT LIKE '%[^0-9]%' AND LEN(LTRIM(RTRIM(GroupID))) <= 9), 0);
DECLARE @Code nvarchar(10) = CASE WHEN @Next < 1000 THEN RIGHT('00' + CAST(@Next AS nvarchar(10)), 3) ELSE CAST(@Next AS nvarchar(10)) END;

INSERT INTO dbo.RawMeterialGroup (GroupID, GroupName) VALUES (@Code, @Name);
DECLARE @Id int = CAST(SCOPE_IDENTITY() AS int);
COMMIT;
SELECT 0 AS Status, @Id AS Id, @Code AS Code;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id, string Code)>(sql, new { Name = name });
        return ((SetupSaveStatus)row.Status, row.Id, row.Code);
    }

    // btnSave_Click (Update): Update RawMeterialGroup Set GroupName = name Where GroupID = code (by ID here).
    public async Task<SetupSaveStatus> UpdateAsync(int id, string name)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.RawMeterialGroup WITH (UPDLOCK, HOLDLOCK) WHERE ID = @Id)
BEGIN ROLLBACK; SELECT 2; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.RawMeterialGroup WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(GroupName)) = @Name AND ID <> @Id)
BEGIN ROLLBACK; SELECT 1; RETURN; END
UPDATE dbo.RawMeterialGroup SET GroupName = @Name WHERE ID = @Id;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        return (SetupSaveStatus)await db.QuerySingleAsync<int>(sql, new { Id = id, Name = name });
    }

    public async Task<string?> GetNameAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<string?>("SELECT ISNULL(GroupName, '') FROM dbo.RawMeterialGroup WHERE ID = @Id", new { Id = id });
    }

    public async Task<List<UsageCount>> GetUsageAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await SetupSql.CountReferencesAsync(db, References, id);
    }

    // btnDelete_Click: delete from RawMeterialGroup Where GroupID = code (by ID here).
    public async Task<bool> DeleteAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync("DELETE FROM dbo.RawMeterialGroup WHERE ID = @Id", new { Id = id }) > 0;
    }
}

/// <summary>
/// Legacy FrmRawMeterialEntry / RawMeterialRepository: RawMeterial. Its trigger trg_RawMeterial_Log copies
/// every update and delete to RawMeterial_Log. The hidden flags (IsNonInventoryItem, IsNonExpireItem,
/// IsNonReceipyItem) are set to 0 on insert, as legacy, and never changed by an update (legacy reset them to 0).
/// </summary>
public class RawMaterialRepository : IRawMaterialRepository
{
    /// <summary>What refers to a raw material id by number. Tables missing from a database are skipped.</summary>
    private static readonly TableReference[] References =
    {
        new("ItemRecipe", "RawMaterialID", "item recipe lines"),
        new("OptionsRecipe", "RawMaterialID", "option recipe lines"),
        new("AddonsRecipe", "RawMaterialID", "add-on recipe lines"),
        new("RMPurchaseOrderDetails", "RawMaterialID", "purchase order lines"),
        new("RMRequisitionOrderDetails", "RawMaterialID", "requisition lines"),
        new("RawMaterialReceiving", "RawMeterialID", "received items"),
        new("RawMaterialReturn", "RawMeterialID", "returned items"),
        new("RawMaterialDML", "RawMeterialID", "damage and lost items"),
        new("RawMaterialStock", "RawMeterialId", "stock rows"),
        new("RawMaterialStockKitchen", "RawMeterialId", "kitchen stock rows"),
        new("RawMaterialKitchenIssueRcv", "RawMaterialId", "kitchen issues"),
        new("RawMaterialKitchenReturn", "RawMaterialId", "kitchen returns"),
        new("RawMaterialStockReconsilation", "RawMeterialId", "stock reconciliation rows"),
        new("SaleRawMaterial", "RawMaterialId", "sale consumption rows"),
        new("SaleRawMaterialPreProduction", "RawMaterialId", "pre-production consumption rows"),
        new("TempRMPurchaseOrder", "RawMaterialID", "unsaved purchase order lines"),
        new("TempRMRequisitionOrder", "RawMaterialID", "unsaved requisition lines"),
        new("TempRawMeterialReceiving", "RawMeterialID", "unsaved receiving lines"),
        new("TempRawMaterialReturn", "RawMeterialID", "unsaved return lines"),
        new("TempRawMaterialDML", "RawMeterialID", "unsaved damage lines"),
        new("TempDML", "RawMaterialID", "unsaved damage lines"),
        new("TempRawMaterialKitchenIssueRcv", "RawMaterialId", "unsaved kitchen issue lines"),
        new("TempRawMaterialKitchenReturn", "RawMaterialId", "unsaved kitchen return lines"),
    };

    /// <summary>The same, where the id is kept as text.</summary>
    private static readonly TableReference[] TextReferences =
    {
        new("AC_RawMaterialStock", "RawMaterialId", "stock rows", IsText: true),
        new("NonRecipyRawMaterialStock", "RawMeterialId", "non-recipe stock rows", IsText: true),
        new("PreparationItem_RawMeterialStock", "RawMeterialId", "preparation stock rows", IsText: true),
        new("FinalProduct_RawMeterialStock", "RawMeterialId", "final product stock rows", IsText: true),
    };

    private readonly IDbConnectionFactory _connectionFactory;

    public RawMaterialRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    /// <summary>
    /// SelectAll(""): legacy joins the group and units with LEFT JOIN too. The last purchase CPU is what legacy's
    /// SelectAll(id) put in the form when a row was opened (RawMaterialReceiving, newest RecDT first).
    /// </summary>
    public async Task<List<RawMaterialDto>> GetAllAsync()
    {
        const string sql = @"
SELECT r.ID AS Id, ISNULL(r.Name, '') AS Name,
       r.GroupID AS GroupId, ISNULL(g.GroupName, '') AS GroupName,
       r.UnitTypeID AS UnitTypeId, ISNULL(u.UnitName, '') AS UnitName,
       r.CPU AS Cpu, lp.CPU AS LastPurchaseCpu, r.ROL AS Rol, r.ReceipeCPU AS RecipeCpu,
       r.ReceipeUnitTypeId AS RecipeUnitTypeId, ISNULL(u2.UnitName, '') AS RecipeUnitName,
       r.ConversionRate AS ConversionRate
FROM dbo.RawMeterial r
LEFT JOIN dbo.RawMeterialGroup g ON g.ID = r.GroupID
LEFT JOIN dbo.UnitType u ON u.ID = r.UnitTypeID
LEFT JOIN dbo.UnitType u2 ON u2.ID = r.ReceipeUnitTypeId
OUTER APPLY (SELECT TOP (1) x.CPU FROM dbo.RawMaterialReceiving x
             WHERE x.RawMeterialID = r.ID ORDER BY x.RecDT DESC, x.ID DESC) lp
ORDER BY r.ID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<RawMaterialDto>(sql)).ToList();
    }

    public async Task<List<SetupOptionDto>> GetGroupsAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<SetupOptionDto>(
            "SELECT ID AS Id, ISNULL(GroupName, '') AS Name FROM dbo.RawMeterialGroup ORDER BY ID")).ToList();
    }

    public async Task<List<SetupOptionDto>> GetUnitsAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<SetupOptionDto>(
            "SELECT ID AS Id, ISNULL(UnitName, '') AS Name FROM dbo.UnitType ORDER BY ID")).ToList();
    }

    /// <summary>
    /// Save / Update in one transaction: the row (on update), group, unit and recipe unit must exist and the name
    /// must be unused by another raw material. Recipe CPU = CPU / conversion rate, rounded to 4 decimals; on update
    /// the stored conversion rate is used (legacy locks the field once saved).
    /// </summary>
    public async Task<(RawMaterialSaveStatus Status, RawMaterialDto? Saved)> SaveAsync(RawMaterialDto rawMaterial, string userId)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
DECLARE @Rate decimal(19, 4) = @ConversionRate;
IF @Id > 0
BEGIN
    SELECT @Rate = ConversionRate FROM dbo.RawMeterial WITH (UPDLOCK, HOLDLOCK) WHERE ID = @Id;
    IF @@ROWCOUNT = 0 BEGIN ROLLBACK; SELECT 2 AS Status, 0 AS Id, CAST(0 AS decimal(19, 4)) AS Rate, CAST(0 AS decimal(19, 4)) AS RecipeCpu; RETURN; END
END
IF NOT EXISTS (SELECT 1 FROM dbo.RawMeterialGroup WITH (HOLDLOCK) WHERE ID = @GroupId)
BEGIN ROLLBACK; SELECT 3 AS Status, 0 AS Id, CAST(0 AS decimal(19, 4)) AS Rate, CAST(0 AS decimal(19, 4)) AS RecipeCpu; RETURN; END
IF NOT EXISTS (SELECT 1 FROM dbo.UnitType WITH (HOLDLOCK) WHERE ID = @UnitTypeId)
BEGIN ROLLBACK; SELECT 4 AS Status, 0 AS Id, CAST(0 AS decimal(19, 4)) AS Rate, CAST(0 AS decimal(19, 4)) AS RecipeCpu; RETURN; END
IF NOT EXISTS (SELECT 1 FROM dbo.UnitType WITH (HOLDLOCK) WHERE ID = @RecipeUnitTypeId)
BEGIN ROLLBACK; SELECT 5 AS Status, 0 AS Id, CAST(0 AS decimal(19, 4)) AS Rate, CAST(0 AS decimal(19, 4)) AS RecipeCpu; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.RawMeterial WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(Name)) = @Name AND ID <> @Id)
BEGIN ROLLBACK; SELECT 1 AS Status, 0 AS Id, CAST(0 AS decimal(19, 4)) AS Rate, CAST(0 AS decimal(19, 4)) AS RecipeCpu; RETURN; END

DECLARE @RecipeCpu decimal(19, 4) = CASE WHEN @Rate > 0
    THEN ROUND(CAST(@Cpu AS decimal(38, 12)) / CAST(@Rate AS decimal(38, 12)), 4) ELSE 0 END;

IF @Id > 0
    UPDATE dbo.RawMeterial
    SET Name = @Name, GroupID = @GroupId, UnitTypeID = @UnitTypeId, CPU = @Cpu, ROL = @Rol,
        ReceipeCPU = @RecipeCpu, ReceipeUnitTypeId = @RecipeUnitTypeId, UpdateDate = GETDATE(), UpdateBy = @UserId
    WHERE ID = @Id;
ELSE
BEGIN
    INSERT INTO dbo.RawMeterial (Name, GroupID, UnitTypeID, CPU, ROL, ReceipeCPU, ReceipeUnitTypeId, ConversionRate,
                                 IsNonInventoryItem, IsNonExpireItem, IsNonReceipyItem, CreatedDate, CreateBy)
    VALUES (@Name, @GroupId, @UnitTypeId, @Cpu, @Rol, @RecipeCpu, @RecipeUnitTypeId, @Rate, 0, 0, 0, GETDATE(), @UserId);
    SET @Id = CAST(SCOPE_IDENTITY() AS int);
END
COMMIT;
SELECT 0 AS Status, @Id AS Id, @Rate AS Rate, @RecipeCpu AS RecipeCpu;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id, decimal Rate, decimal RecipeCpu)>(sql, new
        {
            Id = rawMaterial.Id,
            rawMaterial.Name,
            rawMaterial.GroupId,
            rawMaterial.UnitTypeId,
            rawMaterial.Cpu,
            rawMaterial.Rol,
            rawMaterial.ConversionRate,
            rawMaterial.RecipeUnitTypeId,
            UserId = userId,
        });
        var status = (RawMaterialSaveStatus)row.Status;
        if (status != RawMaterialSaveStatus.Saved)
        {
            return (status, null);
        }

        rawMaterial.Id = row.Id;
        rawMaterial.ConversionRate = row.Rate;
        rawMaterial.RecipeCpu = row.RecipeCpu;
        return (status, rawMaterial);
    }

    public async Task<string?> GetNameAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<string?>("SELECT ISNULL(Name, '') FROM dbo.RawMeterial WHERE ID = @Id", new { Id = id });
    }

    public async Task<List<UsageCount>> GetUsageAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        var usage = await SetupSql.CountReferencesAsync(db, References, id);
        usage.AddRange(await SetupSql.CountReferencesAsync(db, TextReferences, id.ToString()));
        return usage
            .GroupBy(u => u.Label)
            .Select(g => new UsageCount(g.Key, g.Sum(u => u.Count)))
            .ToList();
    }

    // btnDelete_Click: Delete from RawMeterial WHERE ID = id
    public async Task<bool> DeleteAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync("DELETE FROM dbo.RawMeterial WHERE ID = @Id", new { Id = id }) > 0;
    }
}
