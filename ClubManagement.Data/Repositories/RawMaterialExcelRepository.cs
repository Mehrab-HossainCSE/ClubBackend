using System.Data;
using System.Globalization;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy frmRawMaterialExcelDataUpload. Warehouse upload = RawMeterialReceivingRepository.PostReceiveChallan
/// (RawMaterialReceivingSummary + RawMaterialReceiving + RawMaterialStock); kitchen upload =
/// RawMaterialKitchenIssueRcvRepository.Save (RawMaterialKitchenIssueRcv + RawMaterialStock). Each runs in one transaction.
/// Not repeated from legacy: the update of RMPurchaseOrderDetails for an empty PO number, and the delete of the
/// user's unsaved receiving lines (TempRawMeterialReceiving), which have nothing to do with an Excel upload.
/// </summary>
public class RawMaterialExcelRepository : IRawMaterialExcelRepository
{
    private const string UploadRef = "Excel Upload";

    private readonly IDbConnectionFactory _connectionFactory;

    public RawMaterialExcelRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<bool> TracksExpiryAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<bool?>("SELECT TOP (1) IsRawMaterialExpire FROM dbo.SoftwareConfiguration") == true;
    }

    public async Task<List<SetupOptionDto>> GetSuppliersAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<SetupOptionDto>(
            "SELECT SupplierID AS Id, LTRIM(RTRIM(ISNULL(SupplierName, ''))) AS Name FROM dbo.Supplier ORDER BY SupplierName")).ToList();
    }

    public async Task<List<SetupOptionDto>> GetKitchensAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<SetupOptionDto>(
            "SELECT ID AS Id, ISNULL(DepartmentName, '') AS Name FROM dbo.Department ORDER BY ID")).ToList();
    }

    public async Task<List<ExcelRawMaterialDto>> GetRawMaterialsAsync()
    {
        const string sql = @"
SELECT r.ID AS Id, LTRIM(RTRIM(ISNULL(r.Name, ''))) AS Name, r.UnitTypeID AS UnitTypeId, ISNULL(u.UnitName, '') AS UnitName,
       ISNULL(u2.UnitName, '') AS RecipeUnitName, r.CPU AS Cpu, r.ConversionRate AS ConversionRate
FROM dbo.RawMeterial r
LEFT JOIN dbo.UnitType u ON u.ID = r.UnitTypeID
LEFT JOIN dbo.UnitType u2 ON u2.ID = r.ReceipeUnitTypeId
ORDER BY r.ID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<ExcelRawMaterialDto>(sql)).ToList();
    }

    public async Task<(DateTime? Warehouse, DateTime? Kitchen)> GetLastUploadsAsync()
    {
        const string sql = @"
SELECT (SELECT MAX(EntryDate) FROM dbo.RawMaterialReceivingSummary WHERE Ref = @Ref) AS Warehouse,
       (SELECT MAX(EntryDate) FROM dbo.RawMaterialKitchenIssueRcv WHERE IssueNote = @Ref) AS Kitchen";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(DateTime? Warehouse, DateTime? Kitchen)>(sql, new { Ref = UploadRef });
        return row;
    }

    public async Task<(bool SupplierFound, string ChallanNo)> PostWarehouseAsync(int supplierId, IReadOnlyList<ExcelStockLine> lines, string userId)
    {
        using var db = _connectionFactory.CreateConnection();
        db.Open();
        using var tx = db.BeginTransaction(IsolationLevel.Serializable);

        if (await db.ExecuteScalarAsync<int?>("SELECT 1 FROM dbo.Supplier WHERE SupplierID = @Id", new { Id = supplierId }, tx) is null)
        {
            tx.Rollback();
            return (false, string.Empty);
        }

        // GetMaxIdWithParameter("ChallanNo", "0000", "0001", "RawMaterialReceivingSummary", "yyyy/MM/"): the number runs on
        // across months; only the prefix changes.
        var next = await db.ExecuteScalarAsync<int>(@"
SELECT ISNULL(MAX(CAST(RIGHT(ChallanNo, 4) AS int)), 0) + 1
FROM dbo.RawMaterialReceivingSummary WITH (UPDLOCK, HOLDLOCK)
WHERE RIGHT(ChallanNo, 4) NOT LIKE '%[^0-9]%' AND LEN(ChallanNo) >= 4", transaction: tx);
        var now = DateTime.Now;
        var challanNo = $"{now:yyyy}/{now:MM}/{next.ToString("0000", CultureInfo.InvariantCulture)}";
        var total = lines.Sum(l => l.Qty * l.Cpu);
        var entryBy = Fit(userId, 30);

        await db.ExecuteAsync(@"
INSERT INTO dbo.RawMaterialReceivingSummary
    (ShopId, ChallanNo, ChallanSL, Ref, SupplierID, TotalAmt, Commission, CommissionPrcnt, addCost, addCostPrcnt,
     NetAmt, Status, EntryBy, EntryDate, PostedBy, postedDate, Remarks, Review, ReviewOrderby, ReviewOrderDate, PoNo)
VALUES (@ShopId, @ChallanNo, 0, @Ref, @SupplierId, @Total, 0, 0, 0, 0,
        @Total, N'', @EntryBy, @Today, N'', @Today, N'Initial Balance', N'', N'', @Today, N'')",
            new { ShopId = RawMaterialExcelRules.StoreShopId, ChallanNo = challanNo, Ref = UploadRef, SupplierId = supplierId, Total = total, EntryBy = entryBy, Today = now.Date },
            tx);

        // One receiving line per sheet row. QtyRec is in the raw material's unit and ItemTotalAmt = QtyRec x CPU,
        // as the receiving screen writes them (legacy's upload put recipe units in QtyRec).
        await db.ExecuteAsync(@"
INSERT INTO dbo.RawMaterialReceiving
    (ChallanNo, Ref, RecDT, RawMeterialID, SupId, UnitId, CPU, QtyRec, ExpireDate, Status, EntryBy, EntryDate,
     PostBy, PostDate, StandardCPU, BonusQty, addComm, addCost, ItemTotalAmt, CPU_AVG)
VALUES (@ChallanNo, N'', @Now, @RawMaterialId, @SupplierId, @UnitId, @Cpu, @Qty, @ExpireDate, N'', @EntryBy, @Today,
        N'', N'', @Cpu, 0, 0, 0, @Total, 0)",
            lines.Select(l => new
            {
                ChallanNo = challanNo, Now = now, l.RawMaterialId, SupplierId = supplierId, l.UnitId, l.Cpu, l.Qty,
                l.ExpireDate, EntryBy = entryBy, Today = now.Date, Total = l.Qty * l.Cpu,
            }),
            tx);

        // The store's stock, one lot per raw material and expiry date (in recipe units). Several rows for the same lot
        // add up, and the lot's CPU becomes the weighted average, as legacy's row-by-row update worked out.
        var lots = lines
            .GroupBy(l => (l.RawMaterialId, l.ExpireDate))
            .Select(g =>
            {
                var qty = g.Sum(l => l.StockQty);
                var cpu = qty > 0 ? decimal.Round(g.Sum(l => l.StockQty * l.Cpu) / qty, 4) : g.First().Cpu;
                return new
                {
                    RawMaterialId = g.Key.RawMaterialId, ExpireDate = g.Key.ExpireDate, Qty = qty, Cpu = cpu,
                    Name = g.First().RawMaterialName, UnitId = g.First().UnitId,
                    ShopId = RawMaterialExcelRules.StoreShopId, UserId = Fit(userId, 20), Now = now,
                };
            });
        await db.ExecuteAsync(@"
IF EXISTS (SELECT 1 FROM dbo.RawMaterialStock WITH (UPDLOCK, HOLDLOCK) WHERE RawMeterialId = @RawMaterialId AND ExpireDate = @ExpireDate)
    UPDATE dbo.RawMaterialStock
    SET RawMaterialName = @Name, RcvQty = ISNULL(RcvQty, 0) + @Qty, BAL_QTY = ISNULL(BAL_QTY, 0) + @Qty,
        UpdatedBy = @UserId, UpdatedDate = @Now,
        CPU = CASE WHEN BAL_QTY > 0 THEN ((BAL_QTY * CPU) + (@Qty * @Cpu)) / (BAL_QTY + @Qty) ELSE @Cpu END
    WHERE RawMeterialId = @RawMaterialId AND ExpireDate = @ExpireDate;
ELSE
    INSERT INTO dbo.RawMaterialStock
        (ExpireDate, ShopId, RawMeterialId, RawMaterialName, CPU, BAL_QTY, UnitId, UpdatedBy, UpdatedDate,
         RcvQty, BonusQty, SalesQty, SalesRQty, SupRetQty, DMLQty)
    VALUES (@ExpireDate, @ShopId, @RawMaterialId, @Name, @Cpu, @Qty, @UnitId, @UserId, @Now, @Qty, 0, 0, 0, 0, 0);",
            lots, tx);

        tx.Commit();
        return (true, challanNo);
    }

    public async Task<(string ChallanNo, List<KitchenShortage> Shortages)> PostKitchenAsync(IReadOnlyList<ExcelStockLine> lines, string userId)
    {
        using var db = _connectionFactory.CreateConnection();
        db.Open();
        using var tx = db.BeginTransaction(IsolationLevel.Serializable);

        // SP_GetRawMatCurrentStocksById: the lots that expire more than a day from now and still hold stock. Legacy took
        // whichever came first; the earliest expiry is used here. Legacy also skipped a raw material with no stock
        // without a word and let the lot go below 0; here the whole upload stops and says what is short.
        var needs = lines.GroupBy(l => l.RawMaterialId).Select(g => (Id: g.Key, Name: g.First().RawMaterialName, Qty: g.Sum(l => l.StockQty))).ToList();
        var lots = new Dictionary<int, DateTime>();
        var shortages = new List<KitchenShortage>();
        foreach (var need in needs)
        {
            var lot = await db.QueryFirstOrDefaultAsync<StockLot>(@"
SELECT TOP (1) ExpireDate, SUM(BAL_QTY) AS Qty
FROM dbo.RawMaterialStock WITH (UPDLOCK, HOLDLOCK)
WHERE RawMeterialId = @Id AND DATEDIFF(DAY, GETDATE(), ExpireDate) > 1
GROUP BY ExpireDate
HAVING SUM(BAL_QTY) > 0
ORDER BY ExpireDate", new { need.Id }, tx);
            if (lot is null || lot.Qty < need.Qty)
            {
                shortages.Add(new KitchenShortage(need.Name, need.Qty, lot?.Qty ?? 0));
                continue;
            }
            lots[need.Id] = lot.ExpireDate;
        }
        if (shortages.Count > 0)
        {
            tx.Rollback();
            return (string.Empty, shortages);
        }

        // GetMaxId("ChallanNo", "RawMaterialKitchenIssueRcv", "1000"): the highest number + 1, 1000 for the first.
        var max = await db.ExecuteScalarAsync<long?>(@"
SELECT MAX(CAST(ChallanNo AS bigint)) FROM dbo.RawMaterialKitchenIssueRcv WITH (UPDLOCK, HOLDLOCK)
WHERE ChallanNo <> '' AND ChallanNo NOT LIKE '%[^0-9]%' AND LEN(ChallanNo) <= 18", transaction: tx);
        var challanNo = (max is null ? 1000 : max.Value + 1).ToString(CultureInfo.InvariantCulture);
        var now = DateTime.Now;
        var entryBy = Fit(userId, 30);

        await db.ExecuteAsync(@"
INSERT INTO dbo.RawMaterialKitchenIssueRcv
    (KitchenId, ChallanNo, Ref, IssueNote, IssueDate, ExpireDate, RawMaterialId, UnitId, UnitName, CPU, EntryBy, EntryDate,
     IssueQty, isReceived, ReceivedBy, ReceivedQty, ReceivedNote, RawMaterialName)
VALUES (@KitchenId, @ChallanNo, N'Initial Stock', @Note, @Today, @ExpireDate, @RawMaterialId, @UnitId, @UnitName, @Cpu, @EntryBy, @Today,
        @Qty, 0, N'', 0, N'', @Name)",
            lines.Select(l => new
            {
                l.KitchenId, ChallanNo = challanNo, Note = UploadRef, Today = now.Date, ExpireDate = lots[l.RawMaterialId],
                l.RawMaterialId, l.UnitId, UnitName = Fit(l.UnitName, 50), l.Cpu, EntryBy = entryBy, Qty = l.StockQty,
                Name = Fit(l.RawMaterialName, 100),
            }),
            tx);

        await db.ExecuteAsync(@"
UPDATE dbo.RawMaterialStock
SET BAL_QTY = BAL_QTY - @Qty, KitchenIssueQty = ISNULL(KitchenIssueQty, 0) + @Qty
WHERE RawMeterialId = @Id AND ExpireDate = @ExpireDate",
            needs.Select(n => new { n.Id, n.Qty, ExpireDate = lots[n.Id] }),
            tx);

        tx.Commit();
        return (challanNo, shortages);
    }

    private static string Fit(string value, int max) => value.Length > max ? value[..max] : value;

    private sealed class StockLot
    {
        public DateTime ExpireDate { get; set; }
        public decimal Qty { get; set; }
    }
}
