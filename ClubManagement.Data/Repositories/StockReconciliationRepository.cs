using System.Data;
using System.Globalization;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

public sealed class StockReconciliationRepository : IStockReconciliationRepository
{
    private sealed class LegacyStockRow
    {
        public int ID { get; init; }
        public string Name { get; init; } = "";
        public int GroupID { get; init; }
        public string GroupName { get; init; } = "";
        public string UnitName { get; init; } = "";
        public decimal CPU { get; init; }
        public decimal ReceipeCPU { get; init; }
        public decimal vBalQty { get; init; }
        public DateTime vExpireDate { get; init; }
    }

    private readonly IDbConnectionFactory _factory;
    public StockReconciliationRepository(IDbConnectionFactory factory) => _factory = factory;

    public async Task<StockReconciliationData> GetDataAsync()
    {
        using var db = _factory.CreateConnection();
        var data = new StockReconciliationData();
        data.Locations.Add(new SetupOptionDto { Id = 9999, Name = "Warehouse" });
        data.Locations.AddRange(await db.QueryAsync<SetupOptionDto>("SELECT ID,ISNULL(DepartmentName,'') AS Name FROM dbo.Department ORDER BY DepartmentName"));
        data.Groups.Add(new SetupOptionDto { Id = 0, Name = "ALL" });
        data.Groups.AddRange(await db.QueryAsync<SetupOptionDto>("SELECT ID,ISNULL(GroupName,'') AS Name FROM dbo.RawMeterialGroup ORDER BY GroupName"));
        data.Materials.Add(new SetupOptionDto { Id = 0, Name = "ALL" });
        data.Materials.AddRange(await db.QueryAsync<SetupOptionDto>("SELECT ID,ISNULL(Name,'') AS Name FROM dbo.RawMeterial ORDER BY Name"));
        return data;
    }

    public async Task<List<StockReconciliationLotDto>> GetLotsAsync(int shopId, int? groupId, int? rawMaterialId)
    {
        if (shopId != 9999 && shopId < 1000) return [];
        using var db = _factory.CreateConnection();
        var command = shopId == 9999
            ? "EXEC dbo.SP_GetRawMatStocksByExpireDate '', ''"
            : "EXEC dbo.SP_GetRawMatStocksByExpireDateKitchen '', '', @ShopId";
        var rows = await db.QueryAsync<LegacyStockRow>(command, shopId == 9999 ? null : new { ShopId = shopId });
        return rows.Where(x => (!groupId.HasValue || groupId.Value == 0 || x.GroupID == groupId.Value)
                && (!rawMaterialId.HasValue || rawMaterialId.Value == 0 || x.ID == rawMaterialId.Value))
            .OrderBy(x => x.Name).ThenBy(x => x.vExpireDate)
            .Select(ToLot).ToList();
    }

    public async Task<string?> SaveAsync(string userId, SaveStockReconciliationRequest request)
    {
        using var db = _factory.CreateConnection(); db.Open();
        using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var departmentExists = request.ShopId == 9999 || await db.ExecuteScalarAsync<int?>("SELECT ID FROM dbo.Department WITH (HOLDLOCK) WHERE ID=@ShopId", new { request.ShopId }, tx) is not null;
            if (!departmentExists) { tx.Rollback(); return null; }
            var prefix = $"{DateTime.Now:yyyy/MM}/";
            var next = await db.ExecuteScalarAsync<int>(@"SELECT ISNULL(MAX(TRY_CONVERT(int,RIGHT(StockReconcilationNo,4))),0)+1 FROM dbo.RawMaterialStockReconsilation WITH (UPDLOCK,HOLDLOCK) WHERE StockReconcilationNo LIKE @Prefix+'%'", new { Prefix = prefix }, tx);
            var number = prefix + next.ToString("0000", CultureInfo.InvariantCulture);
            var user = userId.Length > 50 ? userId[..50] : userId;
            var currentLots = await LoadLotsAsync(db, tx, request.ShopId);
            var stockTable = request.ShopId == 9999 ? "RawMaterialStock" : "RawMaterialStockKitchen";
            foreach (var line in request.Lines)
            {
                var lot = currentLots.FirstOrDefault(x => x.RawMaterialId == line.RawMaterialId && x.ExpireDate.Date == line.ExpireDate.Date);
                if (lot is null || lot.StockQty != line.StockQty) { tx.Rollback(); return null; }
                var diff = line.PhysicalQty - line.StockQty;
                await db.ExecuteAsync(@"INSERT dbo.RawMaterialStockReconsilation (StockReconcilationNo,RawMeterialId,StockQty,PhysicalQty,ImbalanceQty,ExpireDate,CreateBy,CreateDate,CPU,ReceipeCPU,ShopId)
VALUES (@Number,@RawMaterialId,@StockQty,@PhysicalQty,@Diff,@ExpireDate,@User,GETDATE(),@Cpu,@RecipeCpu,@ShopId)", new { Number = number, line.RawMaterialId, line.StockQty, line.PhysicalQty, Diff = diff, ExpireDate = line.ExpireDate.Date, User = user, Cpu = lot.Cpu, RecipeCpu = lot.RecipeCpu, request.ShopId }, tx);
                if (diff == 0) continue;
                var column = diff > 0 ? "WonQty" : "WoffQty";
                var updated = await db.ExecuteAsync($@"UPDATE dbo.{stockTable} SET BAL_QTY=ISNULL(BAL_QTY,0)+@Diff,{column}=ISNULL({column},0)+@AbsDiff,UpdatedBy=@User,UpdatedDate=GETDATE()
WHERE ShopId=@ShopId AND RawMeterialId=@RawMaterialId AND ExpireDate=@ExpireDate", new { Diff = diff, AbsDiff = Math.Abs(diff), User = user, request.ShopId, line.RawMaterialId, ExpireDate = line.ExpireDate.Date }, tx);
                if (updated != 1) { tx.Rollback(); return null; }
            }
            tx.Commit();
            return number;
        }
        catch { tx.Rollback(); throw; }
    }

    public async Task<List<StockReconciliationHistoryDto>> GetHistoryAsync(DateTime fromDate, DateTime toDate)
    {
        using var db = _factory.CreateConnection();
        return (await db.QueryAsync<StockReconciliationHistoryDto>(@"SELECT r.StockReconcilationNo AS StockReconciliationNo,MAX(r.CreateDate) AS CreateDate,
CASE WHEN MAX(r.ShopId)=9999 THEN 'Warehouse' ELSE ISNULL(MAX(d.DepartmentName),'') END AS LocationName,COUNT(*) AS LineCount
FROM dbo.RawMaterialStockReconsilation r LEFT JOIN dbo.Department d ON d.ID=r.ShopId
WHERE r.CreateDate>=@FromDate AND r.CreateDate<DATEADD(day,1,@ToDate)
GROUP BY r.StockReconcilationNo ORDER BY MAX(r.CreateDate) DESC", new { FromDate = fromDate.Date, ToDate = toDate.Date })).ToList();
    }

    public async Task<List<StockReconciliationLotDto>> GetReportAsync(string reconciliationNo)
    {
        using var db = _factory.CreateConnection();
        var rows = await db.QueryAsync<StockReconciliationLotDto>(@"SELECT r.RawMeterialId AS RawMaterialId,ISNULL(m.Name,'') AS RawMaterialName,m.GroupID AS GroupId,ISNULL(g.GroupName,'') AS GroupName,ISNULL(u.UnitName,'') AS UnitName,r.ExpireDate,r.CPU AS Cpu,r.ReceipeCPU AS RecipeCpu,r.StockQty,r.PhysicalQty
FROM dbo.RawMaterialStockReconsilation r INNER JOIN dbo.RawMeterial m ON m.ID=r.RawMeterialId LEFT JOIN dbo.RawMeterialGroup g ON g.ID=m.GroupID LEFT JOIN dbo.UnitType u ON u.ID=m.ReceipeUnitTypeId
WHERE r.StockReconcilationNo=@reconciliationNo ORDER BY m.Name,r.ExpireDate", new { reconciliationNo });
        return rows.ToList();
    }

    private static async Task<List<StockReconciliationLotDto>> LoadLotsAsync(IDbConnection db, IDbTransaction tx, int shopId)
    {
        var command = shopId == 9999 ? "EXEC dbo.SP_GetRawMatStocksByExpireDate '', ''" : "EXEC dbo.SP_GetRawMatStocksByExpireDateKitchen '', '', @ShopId";
        var rows = await db.QueryAsync<LegacyStockRow>(command, shopId == 9999 ? null : new { ShopId = shopId }, tx);
        return rows.Select(ToLot).ToList();
    }

    private static StockReconciliationLotDto ToLot(LegacyStockRow row) => new()
    {
        RawMaterialId = row.ID, RawMaterialName = row.Name, GroupId = row.GroupID, GroupName = row.GroupName,
        UnitName = row.UnitName, ExpireDate = row.vExpireDate, Cpu = row.CPU, RecipeCpu = row.ReceipeCPU, StockQty = row.vBalQty,
        PhysicalQty = row.vBalQty
    };
}
