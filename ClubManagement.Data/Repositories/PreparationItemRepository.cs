using System.Data;
using System.Globalization;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;
namespace ClubManagement.Data.Repositories;

/// <summary>Preparation batch production and donation on the existing preparation tables and stock procedures.</summary>
public sealed class PreparationItemRepository : IPreparationItemRepository
{
    private readonly IDbConnectionFactory _factory;
    public PreparationItemRepository(IDbConnectionFactory factory) => _factory = factory;

    public async Task<PreparationItemOperationData> GetProductionDataAsync()
    {
        using var db = _factory.CreateConnection();
        var data = new PreparationItemOperationData();
        data.Items.AddRange(await db.QueryAsync<PreparationItemOptionDto>("SELECT ID,ISNULL(Name,'') AS Name,UnitId,ISNULL(UnitName,'') AS UnitName FROM dbo.PreparationItem ORDER BY Name"));
        data.Requisitions.AddRange(await db.QueryAsync<PreparationItemRequisitionDto>(@"SELECT Code,ISNULL(Name,'') AS Name,ISNULL(Unit,'') AS Unit,ISNULL(SUM(ReqQty),0) AS ReqQty FROM dbo.PreparationItemRequisition WHERE Posted='Y' AND COALESCE(Status,'NEW')='RECEIVED' GROUP BY Code,Name,Unit ORDER BY Name"));
        return data;
    }

    public async Task<PreparationItemProductionPreview?> GetProductionPreviewAsync(int itemId, decimal batchQty)
    {
        using var db = _factory.CreateConnection();
        var item = await db.QueryFirstOrDefaultAsync<PreparationItemOptionDto>("SELECT ID,ISNULL(Name,'') AS Name,UnitId,ISNULL(UnitName,'') AS UnitName FROM dbo.PreparationItem WHERE ID=@itemId", new { itemId });
        if (item is null) return null;
        var lines = await db.QueryAsync<PreparationItemRecipeLineDto>(RecipeQuery, new { ItemId = itemId, BatchQty = batchQty });
        return new PreparationItemProductionPreview { ItemName = item.Name, UnitId = item.UnitId, UnitName = item.UnitName, Lines = lines.ToList() };
    }

    public async Task<string?> SaveProductionAsync(string userId, SavePreparationItemProductionRequest request)
    {
        using var db = _factory.CreateConnection(); db.Open(); using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var item = await db.QueryFirstOrDefaultAsync<PreparationItemOptionDto>("SELECT ID,ISNULL(Name,'') AS Name,UnitId,ISNULL(UnitName,'') AS UnitName FROM dbo.PreparationItem WITH (UPDLOCK,HOLDLOCK) WHERE ID=@ItemId", new { request.ItemId }, tx);
            if (item is null) { tx.Rollback(); return null; }
            if (request.RequisitionCode is > 0)
            {
                var requisitionQty = await db.ExecuteScalarAsync<decimal?>(@"SELECT SUM(ReqQty) FROM dbo.PreparationItemRequisition WITH (UPDLOCK,HOLDLOCK) WHERE Code=@Code AND Posted='Y' AND COALESCE(Status,'NEW')='RECEIVED'", new { Code = request.RequisitionCode }, tx);
                if (requisitionQty is null || request.BatchQty > requisitionQty) { tx.Rollback(); return null; }
            }
            var lines = (await db.QueryAsync<PreparationItemRecipeLineDto>(RecipeQuery.Replace("dbo.PreparationItemRecipe", "dbo.PreparationItemRecipe WITH (UPDLOCK,HOLDLOCK)").Replace("dbo.PreparationItem_RawMeterialStock", "dbo.PreparationItem_RawMeterialStock WITH (UPDLOCK,HOLDLOCK)").Replace("dbo.PreparionItem_PreparationItemStock", "dbo.PreparionItem_PreparationItemStock WITH (UPDLOCK,HOLDLOCK)"), new { ItemId = request.ItemId, BatchQty = request.BatchQty }, tx)).ToList();
            if (lines.Count == 0 || lines.Any(x => !x.IsNonInventory && x.RequiredQty > x.BalanceQty)) { tx.Rollback(); return null; }
            var next = await db.ExecuteScalarAsync<decimal>("SELECT ISNULL(MAX(BatchNoSL),0)+1 FROM dbo.PreparationItemProduction WITH (UPDLOCK,HOLDLOCK)", transaction: tx);
            var serverDate = await db.ExecuteScalarAsync<DateTime>("SELECT CAST(GETDATE() AS date)", transaction: tx);
            var batchNo = serverDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + (next % 1_000_000m).ToString("000000", CultureInfo.InvariantCulture);
            var user = userId.Length > 50 ? userId[..50] : userId;
            foreach (var line in lines)
                await db.ExecuteAsync(@"INSERT dbo.PreparationItemProduction (BatchNo,BatchNoSL,PreparationId,PreparationName,BatchQty,PreparationItemUnitId,PreparationItemUnit,ExpiryDate,ElementId,ElementName,Unit,Qty,IssueQty,CreatedBy,CreatedDate,ElementType)
VALUES (@BatchNo,@BatchNoSL,@PreparationId,@PreparationName,@BatchQty,@UnitId,@UnitName,@ExpiryDate,@ElementId,@ElementName,@ElementUnit,@BalanceQty,@IssueQty,@CreatedBy,@CreatedDate,@ElementType)", new { BatchNo = batchNo, BatchNoSL = next, PreparationId = item.Id, PreparationName = item.Name, request.BatchQty, UnitId = item.UnitId, UnitName = item.UnitName, ExpiryDate = request.ExpiryDate.Date, ElementId = line.ElementCode, ElementName = line.ElementName, ElementUnit = line.UnitName, line.BalanceQty, IssueQty = line.RequiredQty, CreatedBy = user, CreatedDate = serverDate, line.ElementType }, tx);
            await db.ExecuteAsync("EXEC dbo.SP_InsertPreparationItemProduction @BatchNo,@CreatedBy", new { BatchNo = batchNo, CreatedBy = user }, tx);
            if (request.RequisitionCode is > 0)
                await db.ExecuteAsync("UPDATE dbo.PreparationItemRequisition SET Status='DONE' WHERE Code=@Code AND Posted='Y' AND COALESCE(Status,'NEW')='RECEIVED'", new { Code = request.RequisitionCode }, tx);
            tx.Commit(); return batchNo;
        }
        catch { tx.Rollback(); throw; }
    }

    public async Task<PreparationItemDonationData> GetDonationDataAsync()
    {
        using var db = _factory.CreateConnection();
        var data = new PreparationItemDonationData();
        data.Lots.AddRange(await db.QueryAsync<PreparationItemProductionLotDto>(@"SELECT ID,BatchNo,CONVERT(nvarchar(50),ItemId) AS ItemId,ISNULL(ItemName,'') AS ItemName,ISNULL(ItemQty,0) AS ItemQty,ISNULL(UnitId,0) AS UnitId,ISNULL(UnitName,'') AS UnitName,ExpiryDate FROM dbo.PreparationItemProduction WHERE ISNULL(ItemQty,0)>0 ORDER BY ExpiryDate,CreatedDate,ID"));
        return data;
    }

    public async Task<bool> DonateAsync(string userId, PreparationItemDonationBatchRequest request)
    {
        using var db = _factory.CreateConnection(); db.Open(); using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var grouped = request.Donations.GroupBy(x => x.ItemId, StringComparer.OrdinalIgnoreCase).ToList();
            var createdBy = userId.Length > 50 ? userId[..50] : userId; var createdDate = DateTime.Now;
            foreach (var donation in grouped)
            {
                var lots = (await db.QueryAsync<PreparationItemProductionLotDto>(@"SELECT ID,BatchNo,CONVERT(nvarchar(50),ItemId) AS ItemId,ISNULL(ItemName,'') AS ItemName,ISNULL(ItemQty,0) AS ItemQty,ISNULL(UnitId,0) AS UnitId,ISNULL(UnitName,'') AS UnitName,ExpiryDate FROM dbo.PreparationItemProduction WITH (UPDLOCK,HOLDLOCK) WHERE ItemId=@ItemId AND ISNULL(ItemQty,0)>0 ORDER BY ExpiryDate,CreatedDate,ID", new { ItemId = donation.Key }, tx)).ToList();
                var requestedQty = donation.Sum(x => x.ItemQty);
                if (lots.Sum(x => x.ItemQty) < requestedQty || lots.Count == 0) { tx.Rollback(); return false; }
                var first = lots[0];
                await db.ExecuteAsync("INSERT dbo.PreparationItemDonation (ItemId,ItemName,ItemQty,CreatedBy,CreatedDate,Remarks) VALUES (@ItemId,@ItemName,@ItemQty,@CreatedBy,@CreatedDate,@Remarks)", new { ItemId = donation.Key, ItemName = first.ItemName, ItemQty = requestedQty, CreatedBy = createdBy, CreatedDate = createdDate, Remarks = request.Remarks ?? "" }, tx);
                var remaining = requestedQty;
                foreach (var lot in lots)
                {
                    var take = Math.Min(lot.ItemQty, remaining);
                    if (take <= 0) break;
                    await db.ExecuteAsync("UPDATE dbo.PreparationItemProduction SET ItemQty=ItemQty-@Take WHERE ID=@Id", new { Take = take, Id = lot.Id }, tx);
                    remaining -= take;
                }
            }
            tx.Commit(); return true;
        }
        catch { tx.Rollback(); throw; }
    }

    private const string RecipeQuery = @"
SELECT r.ElementCode,CASE WHEN r.ElementType='RawMeterial' THEN ISNULL(m.Name,'') ELSE ISNULL(p.Name,'') END AS ElementName,
ISNULL(r.UnitName,'') AS UnitName,r.ElementType,CAST(@BatchQty*(r.RecipeQty/NULLIF(r.StandardQty,0)) AS decimal(18,4)) AS RequiredQty,
CAST(CASE WHEN r.ElementType='RawMeterial' THEN ISNULL(rs.BalanceQty,0) ELSE ISNULL(ps.BalanceQty,0) END AS decimal(18,4)) AS BalanceQty,
CAST(CASE WHEN r.ElementType='RawMeterial' AND ISNULL(m.NonInventoryItem,'NO')<>'NO' THEN 1 ELSE 0 END AS bit) AS IsNonInventory
FROM dbo.PreparationItemRecipe r
LEFT JOIN dbo.RawMeterial m ON r.ElementType='RawMeterial' AND m.ID=r.ElementCode
LEFT JOIN dbo.PreparationItem p ON r.ElementType='PreparationItem' AND p.ID=r.ElementCode
OUTER APPLY (SELECT SUM(s.BAL_QTY) AS BalanceQty FROM dbo.PreparationItem_RawMeterialStock s WHERE s.RawMeterialId=r.ElementCode AND s.ExpireDate>=CAST(GETDATE() AS date)) rs
OUTER APPLY (SELECT SUM(s.BAL_QTY) AS BalanceQty FROM dbo.PreparionItem_PreparationItemStock s WHERE s.PreparationId=r.ElementCode AND s.ExpireDate>=CAST(GETDATE() AS date)) ps
WHERE r.PreparationItemId=@ItemId";
}
