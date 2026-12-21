using System.Data;
using System.Globalization;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;
namespace ClubManagement.Data.Repositories;

/// <summary>Raw material receiving and stock return/damage operations on the legacy tables.</summary>
public sealed class RawMaterialStockOperationRepository : IRawMaterialStockOperationRepository
{
    private sealed class PurchaseOrderSupplierRow { public int SupplierId { get; set; } public string SupplierName { get; set; } = ""; }
    private sealed class ChallanReturnLineRow { public int RawMeterialID { get; set; } public int SupId { get; set; } public int UnitId { get; set; } public decimal CPU { get; set; } public decimal QtyRec { get; set; } public DateTime ExpireDate { get; set; } }
    private const string StoreShopId = "9999";
    private readonly IDbConnectionFactory _factory;
    public RawMaterialStockOperationRepository(IDbConnectionFactory factory) => _factory = factory;

    public async Task<ReceivingData> GetReceivingAsync()
    {
        using var db = _factory.CreateConnection();
        var data = new ReceivingData();
        data = new ReceivingData { TracksExpiry = await db.ExecuteScalarAsync<bool?>("SELECT TOP (1) IsRawMaterialExpire FROM dbo.SoftwareConfiguration") == true };
        data.Suppliers.AddRange(await db.QueryAsync<PurchaseOrderSupplierDto>("SELECT SupplierID AS Id,ISNULL(SupplierName,'') AS Name FROM dbo.Supplier ORDER BY SupplierName"));
        data.PurchaseOrders.AddRange(await db.QueryAsync<UnreceivedPurchaseOrderDto>(@"SELECT DISTINCT s.PoNo,s.SupID AS SupplierId,ISNULL(v.SupplierName,'') AS SupplierName,s.DeliveryDt AS DeliveryDate FROM dbo.RMPurchaseOrderSummary s INNER JOIN dbo.RMPurchaseOrderDetails d ON d.PoNo=s.PoNo LEFT JOIN dbo.Supplier v ON v.SupplierID=s.SupID WHERE s.Status='N' AND d.OrderQty>ISNULL(d.RcvQty,0) ORDER BY s.DeliveryDt,s.PoNo"));
        return data;
    }

    public async Task<List<UnreceivedPurchaseOrderLineDto>> GetPurchaseOrderLinesAsync(string poNo)
    {
        using var db = _factory.CreateConnection();
        return (await db.QueryAsync<UnreceivedPurchaseOrderLineDto>(@"SELECT d.RawMaterialID AS RawMaterialId,ISNULL(m.Name,'') AS RawMaterialName,d.UnitID AS UnitId,ISNULL(u.UnitName,'') AS UnitName,d.AppCost,d.OrderQty,ISNULL(d.RcvQty,0) AS RcvQty,ISNULL(m.ConversionRate,1) AS ConversionRate FROM dbo.RMPurchaseOrderDetails d INNER JOIN dbo.RawMeterial m ON m.ID=d.RawMaterialID LEFT JOIN dbo.UnitType u ON u.ID=d.UnitID INNER JOIN dbo.RMPurchaseOrderSummary s ON s.PoNo=d.PoNo WHERE d.PoNo=@poNo AND s.Status='N' AND d.OrderQty>ISNULL(d.RcvQty,0) ORDER BY d.ID", new { poNo })).ToList();
    }

    public async Task<string?> ReceiveAsync(string userId, ReceivePurchaseOrderRequest request)
    {
        using var db = _factory.CreateConnection(); db.Open(); using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var order = await db.QueryFirstOrDefaultAsync<PurchaseOrderSupplierRow>("SELECT s.SupID AS SupplierId,ISNULL(v.SupplierName,'') AS SupplierName FROM dbo.RMPurchaseOrderSummary s WITH (UPDLOCK,HOLDLOCK) LEFT JOIN dbo.Supplier v ON v.SupplierID=s.SupID WHERE s.PoNo=@PoNo AND s.Status='N'", new { request.PoNo }, tx);
            if (order is null || order.SupplierId <= 0 || request.Lines.Count == 0) { tx.Rollback(); return null; }
            var tracksExpiry = await db.ExecuteScalarAsync<bool?>("SELECT TOP (1) IsRawMaterialExpire FROM dbo.SoftwareConfiguration", transaction: tx) == true;
            var poLines = (await db.QueryAsync<UnreceivedPurchaseOrderLineDto>(@"SELECT RawMaterialID AS RawMaterialId,ISNULL(m.Name,'') AS RawMaterialName,d.UnitID AS UnitId,ISNULL(u.UnitName,'') AS UnitName,d.AppCost,d.OrderQty,ISNULL(d.RcvQty,0) AS RcvQty,ISNULL(m.ConversionRate,1) AS ConversionRate FROM dbo.RMPurchaseOrderDetails d WITH (UPDLOCK,HOLDLOCK) INNER JOIN dbo.RawMeterial m ON m.ID=d.RawMaterialID LEFT JOIN dbo.UnitType u ON u.ID=d.UnitID WHERE d.PoNo=@PoNo", new { request.PoNo }, tx)).ToDictionary(x => x.RawMaterialId);
            if (request.Lines.Any(x => !poLines.TryGetValue(x.RawMaterialId, out var p) || x.Qty <= 0 || x.Qty > p.OrderQty - p.RcvQty || x.BonusQty < 0 || x.Cpu <= 0 || (tracksExpiry && (x.ExpireDate is null || x.ExpireDate.Value.Date < DateTime.Today)))) { tx.Rollback(); return null; }
            var now = DateTime.Now; var entry = Fit(userId, 30); var challan = await NextReceiveNoAsync(db, tx, now);
            var total = request.Lines.Sum(x => x.Qty * x.Cpu);
            await db.ExecuteAsync(@"INSERT dbo.RawMaterialReceivingSummary (ShopId,ChallanNo,ChallanSL,Ref,SupplierID,TotalAmt,Commission,CommissionPrcnt,addCost,addCostPrcnt,NetAmt,Status,EntryBy,EntryDate,PostedBy,postedDate,Remarks,Review,ReviewOrderby,ReviewOrderDate,PoNo) VALUES (@ShopId,@Challan,0,@Ref,@SupplierId,@Total,0,0,0,0,@Total,N'',@Entry,@Now,N'',@Now,@Remarks,N'',N'',@Now,@PoNo)", new { ShopId = StoreShopId, Challan = challan, Ref = request.ChallanReference ?? "", SupplierId = order.SupplierId, Total = total, Entry = entry, Now = now, Remarks = request.Remarks ?? "", request.PoNo }, tx);
            foreach (var line in request.Lines)
            {
                var po = poLines[line.RawMaterialId]; var receivedStockQty = (line.Qty + line.BonusQty) * po.ConversionRate; var expireDate = tracksExpiry ? line.ExpireDate!.Value.Date : new DateTime(3000, 1, 1);
                await db.ExecuteAsync(@"INSERT dbo.RawMaterialReceiving (ChallanNo,Ref,RecDT,RawMeterialID,SupId,UnitId,CPU,QtyRec,ExpireDate,Status,EntryBy,EntryDate,PostBy,PostDate,StandardCPU,BonusQty,addComm,addCost,ItemTotalAmt,CPU_AVG) VALUES (@Challan,N'',@Now,@RawMaterialId,@SupplierId,@UnitId,@Cpu,@Qty,@ExpireDate,N'',@Entry,@Now,N'',@Now,@Cpu,@BonusQty,0,0,@ItemTotal,0)", new { Challan = challan, Now = now, line.RawMaterialId, SupplierId = order.SupplierId, po.UnitId, line.Cpu, line.Qty, ExpireDate = expireDate, Entry = entry, line.BonusQty, ItemTotal = line.Qty * line.Cpu }, tx);
                await db.ExecuteAsync("UPDATE dbo.RMPurchaseOrderDetails SET RcvQty=ISNULL(RcvQty,0)+@Qty WHERE PoNo=@PoNo AND RawMaterialID=@RawMaterialId", new { line.Qty, request.PoNo, line.RawMaterialId }, tx);
                await db.ExecuteAsync(@"IF EXISTS (SELECT 1 FROM dbo.RawMaterialStock WITH (UPDLOCK,HOLDLOCK) WHERE RawMeterialId=@RawMaterialId AND ExpireDate=@ExpireDate AND ShopId=@ShopId)
UPDATE dbo.RawMaterialStock SET RawMaterialName=@Name,RcvQty=ISNULL(RcvQty,0)+@Qty,BonusQty=ISNULL(BonusQty,0)+@BonusQty,BAL_QTY=ISNULL(BAL_QTY,0)+@StockQty,UpdatedBy=@Entry,UpdatedDate=@Now,CPU=CASE WHEN BAL_QTY>0 THEN ((BAL_QTY*CPU)+(@StockQty*@Cpu))/(BAL_QTY+@StockQty) ELSE @Cpu END WHERE RawMeterialId=@RawMaterialId AND ExpireDate=@ExpireDate AND ShopId=@ShopId
ELSE INSERT dbo.RawMaterialStock (ExpireDate,ShopId,RawMeterialId,RawMaterialName,CPU,BAL_QTY,UnitId,UpdatedBy,UpdatedDate,RcvQty,BonusQty,SalesQty,SalesRQty,SupRetQty,DMLQty) VALUES (@ExpireDate,@ShopId,@RawMaterialId,@Name,@Cpu,@StockQty,@UnitId,@Entry,@Now,@Qty,@BonusQty,0,0,0,0)", new { ExpireDate = expireDate, ShopId = StoreShopId, line.RawMaterialId, Name = po.RawMaterialName, line.Cpu, StockQty = receivedStockQty, po.UnitId, Entry = entry, Now = now, line.Qty, line.BonusQty }, tx);
            }
            tx.Commit(); return challan;
        }
        catch { tx.Rollback(); throw; }
    }

    public async Task<StockOperationData> GetStockOperationDataAsync()
    {
        using var db = _factory.CreateConnection(); var data = new StockOperationData();
        data.Suppliers.AddRange(await db.QueryAsync<PurchaseOrderSupplierDto>("SELECT SupplierID AS Id,ISNULL(SupplierName,'') AS Name FROM dbo.Supplier ORDER BY SupplierName"));
        data.Lots.AddRange(await db.QueryAsync<AvailableStockLotDto>(@"SELECT s.RawMeterialId AS RawMaterialId,ISNULL(s.RawMaterialName,'') AS RawMaterialName,s.UnitId,ISNULL(u.UnitName,'') AS UnitName,s.ExpireDate,s.CPU AS Cpu,ISNULL(s.BAL_QTY,0) AS BalanceQty FROM dbo.RawMaterialStock s LEFT JOIN dbo.UnitType u ON u.ID=s.UnitId WHERE s.ShopId=@ShopId AND ISNULL(s.BAL_QTY,0)>0 ORDER BY s.RawMaterialName,s.ExpireDate", new { ShopId = StoreShopId }));
        return data;
    }

    public async Task<string?> PostStockOperationAsync(string userId, StockOperationRequest request, bool damage)
    {
        if (request.Lines.Count == 0 || request.SupplierId <= 0) return null;
        using var db = _factory.CreateConnection(); db.Open(); using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var supplier = await db.ExecuteScalarAsync<int?>("SELECT 1 FROM dbo.Supplier WHERE SupplierID=@SupplierId", new { request.SupplierId }, tx);
            if (supplier is null) { tx.Rollback(); return null; }
            var now = request.OperationDate == default ? DateTime.Now : request.OperationDate.Date; var entry = Fit(userId, 30);
            var prefix = damage ? $"DML-{now:yyyy}/" : $"Rt-{now:yyyy}/";
            var challan = await NextDocumentNoAsync(db, tx, damage ? "RawMaterialDML" : "RawMaterialReturn", damage ? "ChallanNo" : "ReturnChallanNo", prefix);
            foreach (var line in request.Lines)
            {
                var lot = await db.QueryFirstOrDefaultAsync<AvailableStockLotDto>(@"SELECT s.RawMeterialId AS RawMaterialId,ISNULL(s.RawMaterialName,'') AS RawMaterialName,s.UnitId,ISNULL(u.UnitName,'') AS UnitName,s.ExpireDate,s.CPU AS Cpu,ISNULL(s.BAL_QTY,0) AS BalanceQty FROM dbo.RawMaterialStock s WITH (UPDLOCK,HOLDLOCK) LEFT JOIN dbo.UnitType u ON u.ID=s.UnitId WHERE s.ShopId=@ShopId AND s.RawMeterialId=@RawMaterialId AND s.ExpireDate=@ExpireDate", new { ShopId = StoreShopId, line.RawMaterialId, ExpireDate = line.ExpireDate.Date }, tx);
                if (lot is null || line.Qty <= 0 || line.Qty > lot.BalanceQty) { tx.Rollback(); return null; }
                if (damage)
                    await db.ExecuteAsync(@"INSERT dbo.RawMaterialDML (ChallanNo,ReturnDate,ChallanSL,SupId,RawMeterialID,ReturnStockCPU,DamgeQty,ExpireDate,UnitId,EntryBy,EntryDate,PostedBy,PostedDate,Review,ReviewOrderby,ReviewOrderDate,ReviewBy,ReviewDate,Remarks) VALUES (@Challan,@Date,NULL,@SupplierId,@RawMaterialId,@Cpu,@Qty,@ExpireDate,@UnitId,@Entry,@Date,@Entry,GETDATE(),N'',N'',GETDATE(),N'',GETDATE(),@Remarks)", new { Challan = challan, Date = now, request.SupplierId, line.RawMaterialId, lot.Cpu, line.Qty, ExpireDate = line.ExpireDate.Date, lot.UnitId, Entry = entry, Remarks = request.Remarks ?? "" }, tx);
                else
                    await db.ExecuteAsync(@"INSERT dbo.RawMaterialReturn (ReturnChallanNo,ReturnDate,ChallanSL,SupId,RawMeterialID,ReturnStockCPU,ReturnQty,ExpireDate,UnitId,EntryBy,EntryDate,PostedBy,PostedDate,Review,ReviewOrderby,ReviewOrderDate,ReviewBy,ReviewDate,Remarks) VALUES (@Challan,@Date,NULL,@SupplierId,@RawMaterialId,@Cpu,@Qty,@ExpireDate,@UnitId,@Entry,@Date,@Entry,GETDATE(),N'',N'',GETDATE(),N'',GETDATE(),@Remarks)", new { Challan = challan, Date = now, request.SupplierId, line.RawMaterialId, lot.Cpu, line.Qty, ExpireDate = line.ExpireDate.Date, lot.UnitId, Entry = entry, Remarks = request.Remarks ?? "" }, tx);
                var column = damage ? "DMLQty" : "SupRetQty";
                await db.ExecuteAsync($"UPDATE dbo.RawMaterialStock SET BAL_QTY=BAL_QTY-@Qty,{column}=ISNULL({column},0)+@Qty,UpdatedBy=@Entry,UpdatedDate=@Date WHERE ShopId=@ShopId AND RawMeterialId=@RawMaterialId AND ExpireDate=@ExpireDate", new { line.Qty, Entry = entry, Date = now, ShopId = StoreShopId, line.RawMaterialId, ExpireDate = line.ExpireDate.Date }, tx);
            }
            tx.Commit(); return challan;
        }
        catch { tx.Rollback(); throw; }
    }

    public async Task<ChallanReturnData> GetChallanReturnsAsync(int? supplierId)
    {
        using var db = _factory.CreateConnection(); var data = new ChallanReturnData();
        data.Suppliers.AddRange(await db.QueryAsync<PurchaseOrderSupplierDto>("SELECT SupplierID AS Id,ISNULL(SupplierName,'') AS Name FROM dbo.Supplier ORDER BY SupplierName"));
        if (supplierId is > 0)
            data.Challans.AddRange(await db.QueryAsync<ReceivingChallanDto>(@"SELECT s.ChallanNo,s.SupplierID AS SupplierId,ISNULL(v.SupplierName,'') AS SupplierName,s.postedDate AS PostedDate FROM dbo.RawMaterialReceivingSummary s LEFT JOIN dbo.Supplier v ON v.SupplierID=s.SupplierID WHERE s.SupplierID=@supplierId AND ISNULL(s.IsChallanReturn,0)=0 ORDER BY s.postedDate DESC", new { supplierId }));
        return data;
    }

    public async Task<string?> PostChallanReturnAsync(string userId, PostChallanReturnRequest request)
    {
        using var db = _factory.CreateConnection(); db.Open(); using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var source = (await db.QueryAsync<ChallanReturnLineRow>(@"SELECT r.RawMeterialID,r.SupId,r.UnitId,r.CPU,r.QtyRec,r.ExpireDate FROM dbo.RawMaterialReceiving r WITH (UPDLOCK,HOLDLOCK) INNER JOIN dbo.RawMaterialReceivingSummary s ON s.ChallanNo=r.ChallanNo WHERE r.ChallanNo=@ChallanNo AND ISNULL(s.IsChallanReturn,0)=0", new { request.ChallanNo }, tx)).ToList();
            if (source.Count == 0) { tx.Rollback(); return null; }
            var first = source[0]; var challan = await NextDocumentNoAsync(db, tx, "RawMaterialReturn", "ReturnChallanNo", $"Rt-{DateTime.Now:yyyy}/"); var now = DateTime.Now; var entry = Fit(userId, 30);
            foreach (var line in source)
            {
                var conversion = await db.ExecuteScalarAsync<decimal?>("SELECT ConversionRate FROM dbo.RawMeterial WHERE ID=@Id", new { Id = line.RawMeterialID }, tx) ?? 1m;
                var qty = line.QtyRec * conversion;
                var stock = await db.ExecuteScalarAsync<decimal?>("SELECT BAL_QTY FROM dbo.RawMaterialStock WITH (UPDLOCK,HOLDLOCK) WHERE ShopId=@ShopId AND RawMeterialId=@Id AND ExpireDate=@ExpireDate", new { ShopId = StoreShopId, Id = line.RawMeterialID, ExpireDate = line.ExpireDate.Date }, tx) ?? 0m;
                if (stock < qty) { tx.Rollback(); return null; }
                await db.ExecuteAsync(@"INSERT dbo.RawMaterialReturn (ReturnChallanNo,ReturnDate,ChallanSL,SupId,RawMeterialID,ReturnStockCPU,ReturnQty,ExpireDate,UnitId,EntryBy,EntryDate,PostedBy,PostedDate,Review,ReviewOrderby,ReviewOrderDate,ReviewBy,ReviewDate,Remarks) VALUES (@Challan,@Date,NULL,@SupplierId,@Id,@Cpu,@Qty,@ExpireDate,@UnitId,@Entry,@Date,@Entry,GETDATE(),N'',N'',GETDATE(),N'',GETDATE(),@Remarks)", new { Challan = challan, Date = now, SupplierId = line.SupId, Id = line.RawMeterialID, line.CPU, Qty = qty, ExpireDate = line.ExpireDate.Date, UnitId = line.UnitId, Entry = entry, Remarks = request.Remarks ?? "" }, tx);
                await db.ExecuteAsync("UPDATE dbo.RawMaterialStock SET BAL_QTY=BAL_QTY-@Qty,SupRetQty=ISNULL(SupRetQty,0)+@Qty WHERE ShopId=@ShopId AND RawMeterialId=@Id AND ExpireDate=@ExpireDate", new { Qty = qty, ShopId = StoreShopId, Id = line.RawMeterialID, ExpireDate = line.ExpireDate.Date }, tx);
            }
            await db.ExecuteAsync("UPDATE dbo.RawMaterialReceivingSummary SET IsChallanReturn=1 WHERE ChallanNo=@ChallanNo", new { request.ChallanNo }, tx);
            tx.Commit(); return challan;
        }
        catch { tx.Rollback(); throw; }
    }

    public async Task<KitchenOperationData> GetKitchenIssueDataAsync()
    {
        using var db = _factory.CreateConnection();
        var data = new KitchenOperationData();
        data.Kitchens.AddRange(await db.QueryAsync<KitchenLookupDto>(
            "SELECT ID AS Id, ISNULL(DepartmentName, '') AS Name FROM dbo.Department ORDER BY DepartmentName"));
        data.RawMaterials.AddRange(await db.QueryAsync<RawMaterialLookupDto>(@"
SELECT m.ID AS Id, ISNULL(m.Name, '') AS Name, m.UnitTypeID AS UnitId,
       ISNULL(u.UnitName, '') AS UnitName, ISNULL(m.ConversionRate, 1) AS ConversionRate,
       ISNULL(m.ReceipeCPU, 0) AS Cpu,
       ISNULL((SELECT SUM(BAL_QTY) FROM dbo.RawMaterialStock s
               WHERE s.RawMeterialId=m.ID AND s.ShopId=@ShopId), 0) AS BalanceQty
FROM dbo.RawMeterial m
LEFT JOIN dbo.UnitType u ON u.ID=m.UnitTypeID
ORDER BY m.Name", new { ShopId = StoreShopId }));
        return data;
    }

    public async Task<string?> PostKitchenIssueAsync(string userId, PostKitchenIssueRequest request)
    {
        if (request.KitchenId <= 0 || request.Lines.Count == 0) return null;
        using var db = _factory.CreateConnection(); db.Open();
        using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var kitchenExists = await db.ExecuteScalarAsync<int?>(
                "SELECT 1 FROM dbo.Department WITH (UPDLOCK, HOLDLOCK) WHERE ID=@Id",
                new { Id = request.KitchenId }, tx);
            if (kitchenExists is null) { tx.Rollback(); return null; }

            var now = request.IssueDate == default ? DateTime.Now : request.IssueDate.Date;
            var challan = await NextKitchenDocumentNoAsync(db, tx, "RawMaterialKitchenIssueRcv", "ChallanNo", $"IK-{now:yyyyMMdd}-");
            var entry = Fit(userId, 30);
            foreach (var line in request.Lines)
            {
                if (line.Qty <= 0) { tx.Rollback(); return null; }
                var raw = await db.QueryFirstOrDefaultAsync<RawMaterialLookupDto>(@"
SELECT m.ID AS Id, ISNULL(m.Name, '') AS Name, m.UnitTypeID AS UnitId,
       ISNULL(u.UnitName, '') AS UnitName, ISNULL(m.ConversionRate, 1) AS ConversionRate,
       ISNULL(m.ReceipeCPU, 0) AS Cpu, 0 AS BalanceQty
FROM dbo.RawMeterial m LEFT JOIN dbo.UnitType u ON u.ID=m.UnitTypeID
WHERE m.ID=@Id", new { line.RawMaterialId }, tx);
                if (raw is null) { tx.Rollback(); return null; }

                var stockQty = line.Qty * raw.ConversionRate;
                var lot = await db.QueryFirstOrDefaultAsync<dynamic>(@"
SELECT TOP 1 RawMeterialId, ExpireDate, CPU, BAL_QTY AS BalanceQty
FROM dbo.RawMaterialStock WITH (UPDLOCK, HOLDLOCK)
WHERE ShopId=@ShopId AND RawMeterialId=@RawMaterialId AND ISNULL(BAL_QTY,0)>=@StockQty
ORDER BY ExpireDate", new { ShopId = StoreShopId, line.RawMaterialId, StockQty = stockQty }, tx);
                if (lot is null) { tx.Rollback(); return null; }
                DateTime expireDate = lot.ExpireDate;

                await db.ExecuteAsync(@"
INSERT dbo.RawMaterialKitchenIssueRcv
(KitchenId, ChallanNo, Ref, IssueNote, IssueDate, ExpireDate, RawMaterialId,
 UnitId, UnitName, CPU, EntryBy, EntryDate, IssueQty, isReceived,
 ReceivedBy, ReceivedQty, ReceivedNote, RawMaterialName)
VALUES
(@KitchenId, @Challan, @Challan, @Remarks, @Date, @ExpireDate, @RawMaterialId,
 @UnitId, @UnitName, @Cpu, @Entry, @Date, @StockQty, 0,
 N'', 0, N'', @RawMaterialName)",
                    new { request.KitchenId, Challan = challan, Remarks = request.Remarks ?? "", Date = now,
                        ExpireDate = expireDate.Date, line.RawMaterialId, raw.UnitId, raw.UnitName,
                        Cpu = raw.Cpu, Entry = entry, StockQty = stockQty, RawMaterialName = raw.Name }, tx);

                await db.ExecuteAsync(@"
UPDATE dbo.RawMaterialStock
SET BAL_QTY=BAL_QTY-@StockQty,
    KitchenIssueQty=ISNULL(KitchenIssueQty,0)+@StockQty,
    UpdatedBy=@Entry, UpdatedDate=@Date
WHERE ShopId=@ShopId AND RawMeterialId=@RawMaterialId AND ExpireDate=@ExpireDate",
                    new { StockQty = stockQty, Entry = entry, Date = now, ShopId = StoreShopId,
                        line.RawMaterialId, ExpireDate = expireDate.Date }, tx);
            }
            tx.Commit(); return challan;
        }
        catch { tx.Rollback(); throw; }
    }

    public async Task<List<PendingKitchenIssueDto>> GetPendingKitchenIssuesAsync()
    {
        using var db = _factory.CreateConnection();
        return (await db.QueryAsync<PendingKitchenIssueDto>(@"
SELECT DISTINCT r.ChallanNo,
       r.ChallanNo + ' (' + d.DepartmentName + ')' AS Ref,
       r.KitchenId, ISNULL(d.DepartmentName, '') AS KitchenName,
       CAST(MIN(r.IssueDate) AS datetime) AS IssueDate
FROM dbo.RawMaterialKitchenIssueRcv r
LEFT JOIN dbo.Department d ON d.ID=r.KitchenId
WHERE COALESCE(r.isReceived,0)=0
GROUP BY r.ChallanNo, r.KitchenId, d.DepartmentName
ORDER BY MIN(r.IssueDate) DESC, r.ChallanNo DESC")).ToList();
    }

    public async Task<List<PendingKitchenIssueLineDto>> GetPendingKitchenIssueLinesAsync(string challanNo)
    {
        using var db = _factory.CreateConnection();
        return (await db.QueryAsync<PendingKitchenIssueLineDto>(@"
SELECT r.ID AS Id, r.RawMaterialId, ISNULL(r.RawMaterialName, '') AS RawMaterialName,
       r.UnitId, ISNULL(r.UnitName, '') AS UnitName, ISNULL(r.CPU,0) AS Cpu,
       r.ExpireDate, ISNULL(r.IssueQty,0) AS IssueQty,
       ISNULL(r.ReceivedQty,0) AS ReceivedQty
FROM dbo.RawMaterialKitchenIssueRcv r
WHERE r.ChallanNo=@ChallanNo AND COALESCE(r.isReceived,0)=0
ORDER BY r.ID", new { ChallanNo = challanNo })).ToList();
    }

    public async Task<string?> ReceiveKitchenChallanAsync(string userId, ReceiveKitchenChallanRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ChallanNo) || request.Lines.Count == 0) return null;
        using var db = _factory.CreateConnection(); db.Open();
        using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var rows = (await db.QueryAsync<PendingKitchenIssueLineDto>(@"
SELECT r.ID AS Id, r.RawMaterialId, r.UnitId, ISNULL(r.UnitName,'') AS UnitName,
       ISNULL(r.CPU,0) AS Cpu, r.ExpireDate, ISNULL(r.IssueQty,0) AS IssueQty,
       0 AS ReceivedQty
FROM dbo.RawMaterialKitchenIssueRcv r WITH (UPDLOCK, HOLDLOCK)
WHERE r.ChallanNo=@ChallanNo AND COALESCE(r.isReceived,0)=0", new { request.ChallanNo }, tx)).ToList();
            if (rows.Count == 0) { tx.Rollback(); return null; }
            var kitchenId = await db.ExecuteScalarAsync<int>(
                "SELECT TOP 1 KitchenId FROM dbo.RawMaterialKitchenIssueRcv WHERE ChallanNo=@ChallanNo",
                new { request.ChallanNo }, tx);
            var receivedDate = request.ReceivedDate == default ? DateTime.Now : request.ReceivedDate.Date;
            var entry = Fit(userId, 30);
            foreach (var posted in rows)
            {
                var received = request.Lines.FirstOrDefault(x => x.Id == posted.Id);
                var qty = received?.ReceivedQty > 0 ? received.ReceivedQty : posted.IssueQty;
                if (qty <= 0 || qty > posted.IssueQty) { tx.Rollback(); return null; }

                await db.ExecuteAsync(@"
UPDATE dbo.RawMaterialKitchenIssueRcv
SET isReceived=1, ReceivedBy=@Entry, ReceivedDate=@Date,
    ReceivedQty=@Qty, ReceivedNote=@Remarks
WHERE ID=@Id AND COALESCE(isReceived,0)=0",
                    new { Entry = entry, Date = receivedDate, Qty = qty, Remarks = request.Remarks ?? "", Id = posted.Id }, tx);

                await db.ExecuteAsync(@"
IF EXISTS (SELECT 1 FROM dbo.RawMaterialStockKitchen WITH (UPDLOCK,HOLDLOCK)
           WHERE RawMeterialId=@RawMaterialId AND ShopId=@KitchenId AND ExpireDate=@ExpireDate)
UPDATE dbo.RawMaterialStockKitchen
SET CPU=@Cpu, RcvQty=ISNULL(RcvQty,0)+@Qty, BAL_QTY=ISNULL(BAL_QTY,0)+@Qty,
    UpdatedBy=@Entry, UpdatedDate=@Date
WHERE RawMeterialId=@RawMaterialId AND ShopId=@KitchenId AND ExpireDate=@ExpireDate
ELSE
INSERT dbo.RawMaterialStockKitchen
(ShopId, RawMeterialId, CPU, RcvQty, BonusQty, SalesQty, SalesRQty, SupRetQty, DMLQty,
 Bal_Qty, UnitId, UpdatedBy, UpdatedDate, ExpireDate)
VALUES (@KitchenId, @RawMaterialId, @Cpu, @Qty, 0, 0, 0, 0, 0,
        @Qty, @UnitId, @Entry, @Date, @ExpireDate)",
                    new { KitchenId = kitchenId, posted.RawMaterialId, posted.Cpu, Qty = qty,
                        Entry = entry, Date = receivedDate, posted.UnitId, ExpireDate = posted.ExpireDate.Date }, tx);
            }
            tx.Commit(); return request.ChallanNo;
        }
        catch { tx.Rollback(); throw; }
    }

    public async Task<KitchenOperationData> GetKitchenReturnDataAsync()
    {
        using var db = _factory.CreateConnection();
        var data = new KitchenOperationData();
        data.Kitchens.AddRange(await db.QueryAsync<KitchenLookupDto>(
            "SELECT ID AS Id, ISNULL(DepartmentName, '') AS Name FROM dbo.Department ORDER BY DepartmentName"));
        data.RawMaterials.AddRange(await db.QueryAsync<RawMaterialLookupDto>(@"
SELECT m.ID AS Id, ISNULL(m.Name, '') AS Name, m.UnitTypeID AS UnitId,
       ISNULL(u.UnitName, '') AS UnitName, ISNULL(m.ConversionRate,1) AS ConversionRate,
       ISNULL(m.ReceipeCPU,0) AS Cpu, 0 AS BalanceQty
FROM dbo.RawMeterial m LEFT JOIN dbo.UnitType u ON u.ID=m.UnitTypeID
ORDER BY m.Name"));
        return data;
    }

    public async Task<string?> PostKitchenReturnAsync(string userId, PostKitchenReturnRequest request)
    {
        if (request.KitchenId <= 0 || request.Lines.Count == 0) return null;
        using var db = _factory.CreateConnection(); db.Open();
        using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var now = request.ReturnDate == default ? DateTime.Now : request.ReturnDate.Date;
            var challan = await NextKitchenDocumentNoAsync(db, tx, "RawMaterialKitchenReturn", "ChallanNo", $"KR-{now:yyyyMMdd}-");
            var entry = Fit(userId, 30);
            foreach (var line in request.Lines)
            {
                if (line.Qty <= 0) { tx.Rollback(); return null; }
                var raw = await db.QueryFirstOrDefaultAsync<RawMaterialLookupDto>(@"
SELECT m.ID AS Id, ISNULL(m.Name,'') AS Name, m.UnitTypeID AS UnitId,
       ISNULL(u.UnitName,'') AS UnitName, ISNULL(m.ConversionRate,1) AS ConversionRate,
       ISNULL(m.ReceipeCPU,0) AS Cpu, 0 AS BalanceQty
FROM dbo.RawMeterial m LEFT JOIN dbo.UnitType u ON u.ID=m.UnitTypeID
WHERE m.ID=@Id", new { Id = line.RawMaterialId }, tx);
                if (raw is null) { tx.Rollback(); return null; }
                var stockQty = line.Qty * raw.ConversionRate;
                var lot = await db.QueryFirstOrDefaultAsync<dynamic>(@"
SELECT TOP 1 ExpireDate, CPU, BAL_QTY AS BalanceQty
FROM dbo.RawMaterialStockKitchen WITH (UPDLOCK,HOLDLOCK)
WHERE ShopId=@KitchenId AND RawMeterialId=@RawMaterialId AND ISNULL(BAL_QTY,0)>=@StockQty
ORDER BY ExpireDate", new { request.KitchenId, line.RawMaterialId, StockQty = stockQty }, tx);
                if (lot is null) { tx.Rollback(); return null; }
                DateTime expireDate = lot.ExpireDate;

                await db.ExecuteAsync(@"
INSERT dbo.RawMaterialKitchenReturn
(KitchenId, ChallanNo, Ref, RtnNote, RtnDate, RawMaterialId, UnitId, UnitName,
 CPU, EntryBy, EntryDate, RtnQty, RawMaterialName, ExpireDate)
VALUES
(@KitchenId, @Challan, @Challan, @Remarks, @Date, @RawMaterialId, @UnitId, @UnitName,
 @Cpu, @Entry, @Date, @StockQty, @RawMaterialName, @ExpireDate)",
                    new { request.KitchenId, Challan = challan, Remarks = request.Remarks ?? "", Date = now,
                        line.RawMaterialId, raw.UnitId, raw.UnitName, Cpu = raw.Cpu, Entry = entry,
                        StockQty = stockQty, RawMaterialName = raw.Name, ExpireDate = expireDate.Date }, tx);

                await db.ExecuteAsync(@"
UPDATE dbo.RawMaterialStockKitchen
SET BAL_QTY=BAL_QTY-@StockQty,
    KitchenIssueRQty=ISNULL(KitchenIssueRQty,0)+@StockQty,
    UpdatedBy=@Entry, UpdatedDate=@Date
WHERE ShopId=@KitchenId AND RawMeterialId=@RawMaterialId AND ExpireDate=@ExpireDate",
                    new { StockQty = stockQty, Entry = entry, Date = now, request.KitchenId,
                        line.RawMaterialId, ExpireDate = expireDate.Date }, tx);

                await db.ExecuteAsync(@"
IF EXISTS (SELECT 1 FROM dbo.RawMaterialStock WITH (UPDLOCK,HOLDLOCK)
           WHERE ShopId=@StoreShopId AND RawMeterialId=@RawMaterialId AND ExpireDate=@ExpireDate)
UPDATE dbo.RawMaterialStock
SET BAL_QTY=BAL_QTY+@StockQty,
    KitchenIssueRQty=ISNULL(KitchenIssueRQty,0)+@StockQty,
    UpdatedBy=@Entry, UpdatedDate=@Date
WHERE ShopId=@StoreShopId AND RawMeterialId=@RawMaterialId AND ExpireDate=@ExpireDate
ELSE
INSERT dbo.RawMaterialStock
(ExpireDate, ShopId, RawMeterialId, RawMaterialName, CPU, BAL_QTY, UnitId,
 UpdatedBy, UpdatedDate, RcvQty, BonusQty, SalesQty, SalesRQty, SupRetQty, DMLQty)
VALUES (@ExpireDate, @StoreShopId, @RawMaterialId, @RawMaterialName, @Cpu, @StockQty, @UnitId,
        @Entry, @Date, 0, 0, 0, 0, 0, 0)",
                    new { StockQty = stockQty, StoreShopId, RawMaterialName = raw.Name, raw.Cpu, raw.UnitId,
                        Entry = entry, Date = now, line.RawMaterialId, ExpireDate = expireDate.Date }, tx);
            }
            tx.Commit(); return challan;
        }
        catch { tx.Rollback(); throw; }
    }

    private static async Task<string> NextKitchenDocumentNoAsync(IDbConnection db, IDbTransaction tx,
        string table, string column, string prefix)
    {
        var next = await db.ExecuteScalarAsync<int>(
            $"SELECT ISNULL(MAX(TRY_CONVERT(int,RIGHT([{column}],4))),0)+1 FROM dbo.[{table}] WITH (UPDLOCK,HOLDLOCK) WHERE [{column}] LIKE @Prefix+'%'",
            new { Prefix = prefix }, tx);
        return prefix + next.ToString("0000", CultureInfo.InvariantCulture);
    }

    private static async Task<string> NextReceiveNoAsync(IDbConnection db, IDbTransaction tx, DateTime date)
    {
        var next = await db.ExecuteScalarAsync<int>(@"SELECT ISNULL(MAX(TRY_CONVERT(int,RIGHT(ChallanNo,4))),0)+1 FROM dbo.RawMaterialReceivingSummary WITH (UPDLOCK,HOLDLOCK) WHERE ChallanNo LIKE @prefix+'%'", new { prefix = $"{date:yyyy/MM}/" }, tx);
        return $"{date:yyyy/MM}/{next.ToString("0000", CultureInfo.InvariantCulture)}";
    }
    private static async Task<string> NextDocumentNoAsync(IDbConnection db, IDbTransaction tx, string table, string column, string prefix)
    {
        // Identifiers are selected only from the fixed table and column names above.
        var next = await db.ExecuteScalarAsync<int>($"SELECT ISNULL(MAX(TRY_CONVERT(int,RIGHT([{column}],4))),0)+1 FROM dbo.[{table}] WITH (UPDLOCK,HOLDLOCK) WHERE [{column}] LIKE @prefix+'%'", new { prefix }, tx);
        return prefix + next.ToString("0000", CultureInfo.InvariantCulture);
    }
    private static string Fit(string value, int length) => value.Length > length ? value[..length] : value;
}
