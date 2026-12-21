using System.Data;
using System.Globalization;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;
namespace ClubManagement.Data.Repositories;

public sealed class RawMaterialRequisitionRepository : IRawMaterialRequisitionRepository
{
    private sealed class ApprovalLimitRow { public int RawMaterialID { get; set; } public decimal OrderQty { get; set; } }
    private readonly IDbConnectionFactory _factory;
    public RawMaterialRequisitionRepository(IDbConnectionFactory factory) => _factory = factory;

    public async Task<RawMaterialRequisitionData> GetAsync(string userId)
    {
        using var db = _factory.CreateConnection();
        var data = new RawMaterialRequisitionData();
        data.Suppliers.AddRange(await db.QueryAsync<PurchaseOrderSupplierDto>("SELECT SupplierID AS Id, ISNULL(SupplierName,'') AS Name FROM dbo.Supplier ORDER BY SupplierName"));
        data.Groups.AddRange(await db.QueryAsync<PurchaseOrderGroupDto>("SELECT ID AS Id, ISNULL(GroupName,'') AS Name FROM dbo.RawMeterialGroup ORDER BY GroupName"));
        data.Materials.AddRange(await db.QueryAsync<PurchaseOrderMaterialDto>(@"SELECT r.ID AS Id,r.GroupID AS GroupId,ISNULL(r.Name,'') AS Name,r.UnitTypeID AS UnitId,ISNULL(u.UnitName,'') AS UnitName,ISNULL(r.CPU,0) AS Cpu FROM dbo.RawMeterial r LEFT JOIN dbo.UnitType u ON u.ID=r.UnitTypeID ORDER BY r.Name"));
        data.Lines.AddRange(await db.QueryAsync<RequisitionLineDto>(@"SELECT RawMaterialID AS RawMaterialId,ISNULL(RawMaterialName,'') AS RawMaterialName,UnitID AS UnitId,ISNULL(UnitName,'') AS UnitName,AppCost,OrderQty,ISNULL(SupID,'') AS SupplierId FROM dbo.TempRMRequisitionOrder WHERE CreatedBy=@userId ORDER BY ID", new { userId }));
        return data;
    }

    public async Task<bool> AddLineAsync(string userId, AddRequisitionLineRequest request)
    {
        using var db = _factory.CreateConnection();
        const string sql = @"DECLARE @Name nvarchar(80),@UnitId int,@UnitName nvarchar(50);
SELECT @Name=Name,@UnitId=UnitTypeID FROM dbo.RawMeterial WHERE ID=@RawMaterialId;
SELECT @UnitName=UnitName FROM dbo.UnitType WHERE ID=@UnitId;
IF @Name IS NULL OR @UnitName IS NULL THROW 50001,'Selected raw material no longer exists.',1;
IF EXISTS (SELECT 1 FROM dbo.TempRMRequisitionOrder WHERE CreatedBy=@UserId AND LTRIM(RTRIM(SupID))<>CONVERT(nvarchar(20),@SupplierId)) THROW 50002,'Clear the current requisition before changing supplier.',1;
IF EXISTS (SELECT 1 FROM dbo.TempRMRequisitionOrder WHERE CreatedBy=@UserId AND RawMaterialID=@RawMaterialId)
 UPDATE dbo.TempRMRequisitionOrder SET AppCost=@AppCost,OrderQty=OrderQty+@OrderQty,TotalValue=TotalValue+(@AppCost*@OrderQty) WHERE CreatedBy=@UserId AND RawMaterialID=@RawMaterialId;
ELSE INSERT dbo.TempRMRequisitionOrder (PoNo,PoDt,SupID,DeliveryDt,RawMaterialID,RawMaterialName,UnitID,UnitName,AppCost,OrderQty,TotalValue,RcvQty,Remarks,CreatedBy,CreatedDt,PostedBy,PostedDt,Status,UserID)
 VALUES (N'',NULL,CONVERT(nvarchar(20),@SupplierId),NULL,@RawMaterialId,@Name,@UnitId,@UnitName,@AppCost,@OrderQty,@AppCost*@OrderQty,0,N'',@UserId,GETDATE(),N'',NULL,N'',N'');";
        return await db.ExecuteAsync(sql, new { UserId = userId, request.SupplierId, request.RawMaterialId, request.AppCost, request.OrderQty }) > 0;
    }

    public async Task<bool> RemoveLineAsync(string userId, int rawMaterialId)
    {
        using var db = _factory.CreateConnection();
        return await db.ExecuteAsync("DELETE dbo.TempRMRequisitionOrder WHERE CreatedBy=@userId AND RawMaterialID=@rawMaterialId", new { userId, rawMaterialId }) > 0;
    }

    public async Task<string?> PostAsync(string userId, PostRequisitionRequest request)
    {
        using var db = _factory.CreateConnection();
        if (db.State != ConnectionState.Open) db.Open();
        using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var lines = (await db.QueryAsync<RequisitionLineDto>(@"SELECT RawMaterialID AS RawMaterialId,ISNULL(RawMaterialName,'') AS RawMaterialName,UnitID AS UnitId,ISNULL(UnitName,'') AS UnitName,AppCost,OrderQty,ISNULL(SupID,'') AS SupplierId FROM dbo.TempRMRequisitionOrder WITH (UPDLOCK,HOLDLOCK) WHERE CreatedBy=@userId", new { userId }, tx)).ToList();
            if (lines.Count == 0 || lines.Any(l => l.SupplierId.Trim() != request.SupplierId.ToString())) { tx.Rollback(); return null; }
            var poNo = await NextRequisitionNoAsync(db, tx);
            var totalQty = lines.Sum(l => l.OrderQty); var totalValue = lines.Sum(l => l.OrderQty * l.AppCost);
            await db.ExecuteAsync(@"INSERT dbo.RMRequisitionOrderSummary (PoNo,PoDt,SupID,DeliveryDt,TotalQty,TotalValue,Remarks,CreatedBy,CreatedDt,PostedBy,PostedDt,Status,isApproved) VALUES (@PoNo,@PoDate,@SupplierId,@DeliveryDate,@TotalQty,@TotalValue,@Remarks,@UserId,CONVERT(date,GETDATE()),N'',GETDATE(),N'N',0)", new { PoNo = poNo, request.PoDate, request.SupplierId, request.DeliveryDate, TotalQty = totalQty, TotalValue = totalValue, Remarks = request.Remarks ?? "", UserId = userId }, tx);
            foreach (var line in lines)
                await db.ExecuteAsync("INSERT dbo.RMRequisitionOrderDetails (PoNo,RawMaterialID,UnitID,AppCost,OrderQty,TotalValue,RcvQty,OrderApprovedQty,TotalApprovedValue) VALUES (@PoNo,@RawMaterialId,@UnitId,@AppCost,@OrderQty,@TotalValue,0,0,0)", new { PoNo = poNo, line.RawMaterialId, line.UnitId, line.AppCost, line.OrderQty, TotalValue = line.AppCost * line.OrderQty }, tx);
            await db.ExecuteAsync("DELETE dbo.TempRMRequisitionOrder WHERE CreatedBy=@userId", new { userId }, tx);
            tx.Commit(); return poNo;
        }
        catch { tx.Rollback(); throw; }
    }

    public async Task<RequisitionApprovalData> GetApprovalsAsync(string? poNo)
    {
        using var db = _factory.CreateConnection();
        var data = new RequisitionApprovalData();
        data.Requisitions.AddRange(await db.QueryAsync<RequisitionSummaryDto>(@"SELECT s.PoNo,s.PoDt AS PoDate,ISNULL(v.SupplierName,'') AS SupplierName,s.TotalQty,s.TotalValue FROM dbo.RMRequisitionOrderSummary s LEFT JOIN dbo.Supplier v ON v.SupplierID=s.SupID WHERE s.Status='N' AND ISNULL(s.isApproved,0)=0 ORDER BY s.PoDt DESC,s.PoNo DESC"));
        if (!string.IsNullOrWhiteSpace(poNo))
            data.Details.AddRange(await db.QueryAsync<RequisitionDetailDto>(@"SELECT d.RawMaterialID AS RawMaterialId,ISNULL(m.Name,'') AS RawMaterialName,d.UnitID AS UnitId,ISNULL(u.UnitName,'') AS UnitName,d.AppCost,d.OrderQty,d.OrderApprovedQty FROM dbo.RMRequisitionOrderDetails d INNER JOIN dbo.RawMeterial m ON m.ID=d.RawMaterialID LEFT JOIN dbo.UnitType u ON u.ID=d.UnitID INNER JOIN dbo.RMRequisitionOrderSummary s ON s.PoNo=d.PoNo WHERE d.PoNo=@poNo AND s.Status='N' AND ISNULL(s.isApproved,0)=0 ORDER BY d.ID", new { poNo }));
        return data;
    }

    public async Task<bool> ApproveAsync(string userId, ApproveRequisitionRequest request)
    {
        using var db = _factory.CreateConnection(); db.Open(); using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var valid = await db.ExecuteScalarAsync<int?>("SELECT 1 FROM dbo.RMRequisitionOrderSummary WITH (UPDLOCK,HOLDLOCK) WHERE PoNo=@PoNo AND Status='N' AND ISNULL(isApproved,0)=0", new { request.PoNo }, tx);
            if (valid is null) { tx.Rollback(); return false; }
            var original = (await db.QueryAsync<ApprovalLimitRow>("SELECT RawMaterialID,OrderQty FROM dbo.RMRequisitionOrderDetails WHERE PoNo=@PoNo", new { request.PoNo }, tx)).ToDictionary(x => x.RawMaterialID, x => x.OrderQty);
            if (original.Count != request.Lines.Count || request.Lines.Any(x => !original.TryGetValue(x.RawMaterialId, out var requested) || x.ApprovedQty > requested)) { tx.Rollback(); return false; }
            foreach (var line in request.Lines)
                await db.ExecuteAsync("UPDATE dbo.RMRequisitionOrderDetails SET OrderApprovedQty=@ApprovedQty,AppCost=@AppCost,TotalApprovedValue=@Value WHERE PoNo=@PoNo AND RawMaterialID=@RawMaterialId", new { line.ApprovedQty, line.AppCost, Value = line.ApprovedQty * line.AppCost, request.PoNo, line.RawMaterialId }, tx);
            var qty = request.Lines.Sum(x => x.ApprovedQty); var value = request.Lines.Sum(x => x.ApprovedQty * x.AppCost);
            await db.ExecuteAsync("UPDATE dbo.RMRequisitionOrderSummary SET isApproved=1,ApprovedBy=@UserId,ApprovedDate=GETDATE(),TotalApprovedQty=@Qty,TotalApprovedValue=@Value,ApproveRemarks=@Remarks WHERE PoNo=@PoNo", new { UserId = userId, Qty = qty, Value = value, Remarks = request.Remarks ?? "", request.PoNo }, tx);
            tx.Commit(); return true;
        }
        catch { tx.Rollback(); throw; }
    }

    private static async Task<string> NextRequisitionNoAsync(IDbConnection db, IDbTransaction tx)
    {
        var next = await db.ExecuteScalarAsync<int>(@"DECLARE @prefix nvarchar(5)=CONVERT(nvarchar(4),YEAR(GETDATE()))+'-'; SELECT ISNULL(MAX(TRY_CONVERT(int,RIGHT(PoNo,4))),0)+1 FROM dbo.RMRequisitionOrderSummary WITH (UPDLOCK,HOLDLOCK) WHERE PoNo LIKE @prefix+'%'", transaction: tx);
        return $"{DateTime.Today.Year}-{next.ToString("0000", CultureInfo.InvariantCulture)}";
    }
}
