using System.Data;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>Raw Material Purchase Order (legacy RMPurchaseOrderRepository), using the existing temporary and order tables.</summary>
public sealed class RawMaterialPurchaseOrderRepository : IRawMaterialPurchaseOrderRepository
{
    private sealed class ApprovedRequisitionLine { public int RawMaterialId { get; set; } public decimal AppCost { get; set; } public decimal ApprovedQty { get; set; } }
    private readonly IDbConnectionFactory _factory;
    public RawMaterialPurchaseOrderRepository(IDbConnectionFactory factory) => _factory = factory;

    public async Task<RawMaterialPurchaseOrderData> GetAsync(string userId)
    {
        using var db = _factory.CreateConnection();
        var result = new RawMaterialPurchaseOrderData();
        result.Suppliers.AddRange(await db.QueryAsync<PurchaseOrderSupplierDto>("SELECT SupplierID AS Id, ISNULL(SupplierName,'') AS Name FROM dbo.Supplier ORDER BY SupplierName"));
        result.Groups.AddRange(await db.QueryAsync<PurchaseOrderGroupDto>("SELECT ID AS Id, ISNULL(GroupName,'') AS Name FROM dbo.RawMeterialGroup ORDER BY GroupName"));
        result.Materials.AddRange(await db.QueryAsync<PurchaseOrderMaterialDto>(@"SELECT r.ID AS Id, r.GroupID AS GroupId, ISNULL(r.Name,'') AS Name, r.UnitTypeID AS UnitId,
ISNULL(u.UnitName,'') AS UnitName, ISNULL(r.CPU,0) AS Cpu FROM dbo.RawMeterial r LEFT JOIN dbo.UnitType u ON u.ID=r.UnitTypeID ORDER BY r.Name"));
        result.Requisitions.AddRange(await db.QueryAsync<PurchaseOrderRequisitionDto>(@"SELECT DISTINCT s.PoNo, s.SupID AS SupplierId FROM dbo.RMRequisitionOrderSummary s
INNER JOIN dbo.RMRequisitionOrderDetails d ON s.PoNo=d.PoNo WHERE s.Status='N' AND s.isApproved=1 ORDER BY s.PoNo"));
        result.Lines.AddRange(await db.QueryAsync<PurchaseOrderLineDto>(@"SELECT RawMaterialID AS RawMaterialId, ISNULL(RawMaterialName,'') AS RawMaterialName,
UnitID AS UnitId, ISNULL(UnitName,'') AS UnitName, AppCost, OrderQty, ISNULL(SupID,'') AS SupplierId,ISNULL(OrderApprovedQty,0) AS OrderApprovedQty
FROM dbo.TempRMPurchaseOrder WHERE CreatedBy=@userId ORDER BY ID", new { userId }));
        if (result.Lines.Count > 0 && result.Lines.All(x => x.OrderApprovedQty > 0))
            result.LoadedRequisitionNo = await db.ExecuteScalarAsync<string>(@"SELECT TOP (1) s.PoNo FROM dbo.RMRequisitionOrderSummary s WHERE s.SupID=TRY_CONVERT(int,@SupplierId) AND s.Status='N' AND ISNULL(s.isApproved,0)=1
AND (SELECT COUNT(1) FROM dbo.RMRequisitionOrderDetails d WHERE d.PoNo=s.PoNo AND d.OrderApprovedQty>0)=(SELECT COUNT(1) FROM dbo.TempRMPurchaseOrder t WHERE t.CreatedBy=@UserId)
AND NOT EXISTS (SELECT 1 FROM dbo.RMRequisitionOrderDetails d WHERE d.PoNo=s.PoNo AND d.OrderApprovedQty>0 AND NOT EXISTS (SELECT 1 FROM dbo.TempRMPurchaseOrder t WHERE t.CreatedBy=@UserId AND t.RawMaterialID=d.RawMaterialID AND t.OrderQty=d.OrderApprovedQty AND t.AppCost=d.AppCost)) ORDER BY s.PoNo DESC", new { SupplierId = result.Lines[0].SupplierId, UserId = userId }) ?? "";
        return result;
    }

    public async Task<bool> AddLineAsync(string userId, PurchaseOrderAddLineRequest request)
    {
        using var db = _factory.CreateConnection();
        if (await db.ExecuteScalarAsync<int>("SELECT COUNT(1) FROM dbo.TempRMPurchaseOrder WHERE CreatedBy=@userId AND ISNULL(OrderApprovedQty,0)>0", new { userId }) > 0) return false;
        const string sql = @"DECLARE @Name nvarchar(80), @UnitId int, @UnitName nvarchar(50), @SupplierName nvarchar(200);
SELECT @Name=Name,@UnitId=UnitTypeID FROM dbo.RawMeterial WHERE ID=@RawMaterialId;
SELECT @UnitName=UnitName FROM dbo.UnitType WHERE ID=@UnitId;
SELECT @SupplierName=SupplierName FROM dbo.Supplier WHERE SupplierID=@SupplierId;
IF @Name IS NULL OR @UnitName IS NULL OR @SupplierName IS NULL THROW 50001, 'Selected supplier or raw material no longer exists.', 1;
IF EXISTS (SELECT 1 FROM dbo.TempRMPurchaseOrder WHERE CreatedBy=@UserId AND LTRIM(RTRIM(SupID))<>CONVERT(nvarchar(20),@SupplierId))
    THROW 50002, 'Clear the current purchase order before changing supplier.', 1;
IF EXISTS (SELECT 1 FROM dbo.TempRMPurchaseOrder WHERE CreatedBy=@UserId AND RawMaterialID=@RawMaterialId)
 UPDATE dbo.TempRMPurchaseOrder SET AppCost=@AppCost,OrderQty=OrderQty+@OrderQty WHERE CreatedBy=@UserId AND RawMaterialID=@RawMaterialId;
ELSE
 INSERT dbo.TempRMPurchaseOrder (PoNo,PoDt,SupID,DeliveryDt,RawMaterialID,RawMaterialName,UnitID,UnitName,AppCost,OrderQty,TotalValue,RcvQty,Remarks,CreatedBy,CreatedDt,PostedBy,PostedDt,Status,UserID,OrderApprovedQty,TotalApprovedValue)
 VALUES (N'',NULL,CONVERT(nvarchar(20),@SupplierId),NULL,@RawMaterialId,@Name,@UnitId,@UnitName,@AppCost,@OrderQty,0,0,N'',@UserId,GETDATE(),N'',NULL,N'',N'',0,0);";
        return await db.ExecuteAsync(sql, new { UserId = userId, request.SupplierId, request.RawMaterialId, request.AppCost, request.OrderQty }) > 0;
    }

    public async Task<bool> RemoveLineAsync(string userId, int rawMaterialId)
    {
        using var db = _factory.CreateConnection();
        if (await db.ExecuteScalarAsync<int>("SELECT COUNT(1) FROM dbo.TempRMPurchaseOrder WHERE CreatedBy=@userId AND ISNULL(OrderApprovedQty,0)>0", new { userId }) > 0) return false;
        return await db.ExecuteAsync("DELETE dbo.TempRMPurchaseOrder WHERE CreatedBy=@userId AND RawMaterialID=@rawMaterialId", new { userId, rawMaterialId }) > 0;
    }

    public async Task<bool> LoadApprovedRequisitionAsync(string userId, LoadApprovedRequisitionRequest request)
    {
        using var db = _factory.CreateConnection(); db.Open(); using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var pending = await db.ExecuteScalarAsync<int?>(@"SELECT 1 FROM dbo.RMRequisitionOrderSummary WITH (UPDLOCK,HOLDLOCK) WHERE PoNo=@RequisitionNo AND SupID=@SupplierId AND Status='N' AND ISNULL(isApproved,0)=1", new { request.RequisitionNo, request.SupplierId }, tx);
            var current = await db.ExecuteScalarAsync<int>("SELECT COUNT(1) FROM dbo.TempRMPurchaseOrder WITH (UPDLOCK,HOLDLOCK) WHERE CreatedBy=@userId", new { userId }, tx);
            if (pending is null || current > 0) { tx.Rollback(); return false; }
            var lines = await db.QueryAsync<ApprovedRequisitionLine>(@"SELECT d.RawMaterialID AS RawMaterialId,d.AppCost,d.OrderApprovedQty AS ApprovedQty FROM dbo.RMRequisitionOrderDetails d WHERE d.PoNo=@RequisitionNo AND d.OrderApprovedQty>0", new { request.RequisitionNo }, tx);
            if (!lines.Any()) { tx.Rollback(); return false; }
            foreach (var line in lines)
                await db.ExecuteAsync(@"INSERT dbo.TempRMPurchaseOrder (PoNo,PoDt,SupID,DeliveryDt,RawMaterialID,RawMaterialName,UnitID,UnitName,AppCost,OrderQty,TotalValue,RcvQty,Remarks,CreatedBy,CreatedDt,PostedBy,PostedDt,Status,UserID,OrderApprovedQty,TotalApprovedValue)
SELECT N'',NULL,CONVERT(nvarchar(20),@SupplierId),NULL,m.ID,m.Name,d.UnitID,u.UnitName,d.AppCost,d.OrderApprovedQty,d.TotalApprovedValue,0,N'',@UserId,GETDATE(),N'',NULL,N'',N'',d.OrderApprovedQty,d.TotalApprovedValue
FROM dbo.RMRequisitionOrderDetails d INNER JOIN dbo.RawMeterial m ON m.ID=d.RawMaterialID INNER JOIN dbo.UnitType u ON u.ID=d.UnitID WHERE d.PoNo=@RequisitionNo AND d.RawMaterialID=@RawMaterialId", new { request.SupplierId, UserId = userId, request.RequisitionNo, line.RawMaterialId }, tx);
            tx.Commit(); return true;
        }
        catch { tx.Rollback(); throw; }
    }

    public async Task<string?> PostAsync(string userId, PostPurchaseOrderRequest request)
    {
        using var db = _factory.CreateConnection();
        if (db.State != ConnectionState.Open) db.Open();
        using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var lines = (await db.QueryAsync<PurchaseOrderLineDto>(@"SELECT RawMaterialID AS RawMaterialId, ISNULL(RawMaterialName,'') AS RawMaterialName, UnitID AS UnitId, ISNULL(UnitName,'') AS UnitName, AppCost, OrderQty, ISNULL(SupID,'') AS SupplierId,ISNULL(OrderApprovedQty,0) AS OrderApprovedQty
FROM dbo.TempRMPurchaseOrder WITH (UPDLOCK,HOLDLOCK) WHERE CreatedBy=@userId", new { userId }, tx)).ToList();
            if (lines.Count == 0 || lines.Any(l => l.SupplierId.Trim() != request.SupplierId.ToString())) { tx.Rollback(); return null; }
            if (!string.IsNullOrWhiteSpace(request.RequisitionNo))
            {
                var approved = (await db.QueryAsync<ApprovedRequisitionLine>(@"SELECT d.RawMaterialID AS RawMaterialId,d.AppCost,d.OrderApprovedQty AS ApprovedQty FROM dbo.RMRequisitionOrderDetails d INNER JOIN dbo.RMRequisitionOrderSummary s ON s.PoNo=d.PoNo WHERE d.PoNo=@RequisitionNo AND s.SupID=@SupplierId AND s.Status='N' AND ISNULL(s.isApproved,0)=1 AND d.OrderApprovedQty>0", new { request.RequisitionNo, request.SupplierId }, tx)).ToDictionary(x => x.RawMaterialId);
                if (approved.Count != lines.Count || lines.Any(l => !approved.TryGetValue(l.RawMaterialId, out var a) || a.ApprovedQty != l.OrderQty || a.ApprovedQty != l.OrderApprovedQty || a.AppCost != l.AppCost)) { tx.Rollback(); return null; }
            }
            var poNo = await db.ExecuteScalarAsync<string>(@"DECLARE @prefix nvarchar(5)=CONVERT(nvarchar(4),YEAR(GETDATE()))+'-';
DECLARE @next int=(SELECT ISNULL(MAX(TRY_CONVERT(int,RIGHT(PoNo,4))),0)+1 FROM dbo.RMPurchaseOrderSummary WITH (UPDLOCK,HOLDLOCK) WHERE PoNo LIKE @prefix+'%');
SELECT @prefix+RIGHT('0000'+CONVERT(varchar(10),@next),4);", transaction: tx);
            var totalQty = lines.Sum(x => x.OrderQty); var totalValue = lines.Sum(x => x.OrderQty * x.AppCost);
            await db.ExecuteAsync(@"INSERT dbo.RMPurchaseOrderSummary (PoNo,PoDt,SupID,DeliveryDt,TotalQty,TotalValue,Remarks,CreatedBy,CreatedDt,PostedBy,PostedDt,Status,REQNo)
VALUES (@PoNo,@PoDate,@SupplierId,@DeliveryDate,@TotalQty,@TotalValue,@Remarks,@UserId,CONVERT(date,GETDATE()),N'',GETDATE(),N'N',@ReqNo)", new { PoNo = poNo, request.PoDate, request.SupplierId, request.DeliveryDate, TotalQty = totalQty, TotalValue = totalValue, Remarks = request.Remarks ?? "", UserId = userId, ReqNo = request.RequisitionNo ?? "" }, tx);
            foreach (var line in lines)
                await db.ExecuteAsync(@"INSERT dbo.RMPurchaseOrderDetails (PoNo,RawMaterialID,UnitID,AppCost,OrderQty,TotalValue,RcvQty) VALUES (@PoNo,@RawMaterialId,@UnitId,@AppCost,@OrderQty,@TotalValue,0)", new { PoNo = poNo, line.RawMaterialId, line.UnitId, line.AppCost, line.OrderQty, TotalValue = line.AppCost * line.OrderQty }, tx);
            await db.ExecuteAsync("DELETE dbo.TempRMPurchaseOrder WHERE CreatedBy=@UserId", new { UserId = userId }, tx);
            if (!string.IsNullOrWhiteSpace(request.RequisitionNo))
                await db.ExecuteAsync("UPDATE dbo.RMRequisitionOrderSummary SET Status='Y' WHERE PoNo=@ReqNo", new { ReqNo = request.RequisitionNo }, tx);
            tx.Commit(); return poNo;
        }
        catch { tx.Rollback(); throw; }
    }
}
