using System.Data;
using System.Globalization;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>Reports > Stock Report. Calls the same stored procedures as the WinForms reports, with parameters.</summary>
public class StockReportRepository : IStockReportRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public StockReportRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // Legacy: RawMeterialGroupRepository.SelectAll, RawMeterialRepository.SelectAll (per group), DepartmentRepository.SelectAll.
    public async Task<StockReportLookups> GetLookupsAsync()
    {
        const string sql = @"
SELECT ID AS Id, ISNULL(GroupName, '') AS Name FROM dbo.RawMeterialGroup ORDER BY GroupName;
SELECT ID AS Id, ISNULL(Name, '') AS Name, ISNULL(GroupID, 0) AS GroupId FROM dbo.RawMeterial ORDER BY Name;
SELECT ID AS Id, ISNULL(DepartmentName, '') AS Name FROM dbo.Department ORDER BY DepartmentName;
SELECT DISTINCT r.SupId AS Id, ISNULL(s.SupplierName, '') AS Name
FROM dbo.RawMaterialReceiving r INNER JOIN dbo.Supplier s ON s.SupplierID = r.SupId
ORDER BY Name;";
        using var db = _connectionFactory.CreateConnection();
        using var grid = await db.QueryMultipleAsync(sql);
        return new StockReportLookups
        {
            Groups = (await grid.ReadAsync<ReportOption>()).ToList(),
            Materials = (await grid.ReadAsync<ReportMaterialOption>()).ToList(),
            Kitchens = (await grid.ReadAsync<ReportOption>()).ToList(),
            ReceiveSuppliers = (await grid.ReadAsync<ReportOption>()).ToList()
        };
    }

    /// <summary>Legacy GetChallanNoForReport: distinct challans by entry date and selected kitchen.</summary>
    public async Task<List<string>> GetKitchenIssueChallansAsync(DateTime fromDate, DateTime toDate, int kitchenId)
    {
        const string sql = @"
SELECT DISTINCT ChallanNo
FROM dbo.RawMaterialKitchenIssueRcv
WHERE EntryDate >= @FromDate AND EntryDate < @ToDateExclusive
  AND (@KitchenId = -1 OR KitchenId = @KitchenId)
ORDER BY ChallanNo";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<string>(sql, new
        {
            FromDate = fromDate.Date,
            ToDateExclusive = toDate.Date.AddDays(1),
            KitchenId = kitchenId
        })).ToList();
    }

    /// <summary>Legacy RawMeterialRepository.GetRawMaterialIssueReport: sp_RawMaterialKitchenIssueRcv_rpt.</summary>
    public async Task<List<KitchenIssueReportRow>> GetKitchenIssueReportAsync(KitchenIssueReportRequest request)
    {
        const string sql = @"
EXEC dbo.sp_RawMaterialKitchenIssueRcv_rpt
    @StartDate, @EndDate, @DepartmentId, @RawMaterialId, @GroupId, @ChallanNo";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<KitchenIssueReportRow>(sql, new
        {
            StartDate = request.FromDate!.Value.Date,
            EndDate = request.ToDate!.Value.Date,
            DepartmentId = request.KitchenId.ToString(CultureInfo.InvariantCulture),
            RawMaterialId = request.RawMaterialId.ToString(CultureInfo.InvariantCulture),
            GroupId = request.GroupId.ToString(CultureInfo.InvariantCulture),
            ChallanNo = string.Equals(request.ChallanNo, KitchenIssueReportRequest.All, StringComparison.OrdinalIgnoreCase)
                ? "-1"
                : request.ChallanNo
        }, commandTimeout: 300)).ToList();
    }

    // Legacy LoadReport: "Negative Stock" ticked -> sp_getStockReportOnlyZero (balance <= 0);
    // otherwise sp_getStockReport with @WithZero = "Without Zero" ticked (1 keeps balance > 0 only).
    public async Task<List<RawMaterialStockRow>> GetRawMaterialStockAsync(RawMaterialStockReportRequest request)
    {
        var parameters = new DynamicParameters();
        parameters.Add("@RawmaterialGroup", request.GroupId.ToString(), DbType.String, size: 50);
        parameters.Add("@RawMaterial", request.RawMaterialId.ToString(), DbType.String, size: 50);
        parameters.Add("@Department", request.LocationId.ToString(), DbType.String, size: 10);

        string procedure;
        if (request.Balance == StockBalanceFilter.NegativeOrZero)
        {
            procedure = "dbo.sp_getStockReportOnlyZero";
        }
        else
        {
            procedure = "dbo.sp_getStockReport";
            parameters.Add("@WithZero", request.Balance == StockBalanceFilter.WithoutZero, DbType.Boolean);
        }

        using var db = _connectionFactory.CreateConnection();
        var rows = await db.QueryAsync<RawMaterialStockProcRow>(procedure, parameters, commandType: CommandType.StoredProcedure, commandTimeout: 120);
        return rows.Select(r => new RawMaterialStockRow
        {
            ShopId = r.ShopId ?? string.Empty,
            DepartmentName = r.DepartmentName ?? string.Empty,
            RawMeterialId = r.RawMeterialId,
            Name = (r.Name ?? string.Empty).Trim(),
            UnitName = r.UnitName ?? string.Empty,
            ExpireDate = r.ExpireDate,
            CPU = r.CPU ?? 0,
            RcvQty = r.RcvQty ?? 0,
            BonusQty = r.BonusQty ?? 0,
            SalesQty = r.SalesQty ?? 0,
            SalesRQty = r.SalesRQty ?? 0,
            SupRetQty = r.SupRetQty ?? 0,
            DMLQty = r.DMLQty ?? 0,
            WoffQty = r.WoffQty ?? 0,
            WonQty = r.WonQty ?? 0,
            BalQty = r.BAL_QTY ?? 0,
            BalanceValue = r.BalanceValue ?? 0
        }).ToList();
    }

    // Legacy passes the dates as ToShortDateString() into nvarchar parameters; yyyyMMdd converts the same under any DATEFORMAT.
    public async Task<List<RawMaterialConsumptionRow>> GetRawMaterialConsumptionAsync(DateTime fromDate, DateTime toDate, int groupId, int rawMaterialId, int kitchenId)
    {
        using var db = _connectionFactory.CreateConnection();

        // The procedure compares RawMeterialGroup.GroupID (the group code, e.g. "004") as text, while legacy passed
        // the group's ID ("4"), so groups whose code differs from their ID never matched. The code is passed instead.
        var groupCode = groupId == -1
            ? "-1"
            : await db.ExecuteScalarAsync<string?>("SELECT GroupID FROM dbo.RawMeterialGroup WHERE ID = @groupId", new { groupId }) ?? groupId.ToString();

        var parameters = new DynamicParameters();
        parameters.Add("@RawMaterialGroupId", groupCode, DbType.String, size: 50);
        parameters.Add("@RawMaterialId", rawMaterialId.ToString(), DbType.String, size: 50);
        parameters.Add("@sDT", SqlDate(fromDate), DbType.String, size: 30);
        parameters.Add("@eDT", SqlDate(toDate), DbType.String, size: 30);
        parameters.Add("@type", string.Empty, DbType.String, size: 30);
        parameters.Add("@Department", kitchenId, DbType.Int32);

        var rows = await db.QueryAsync<RawMaterialConsumptionProcRow>("dbo.GetRawMaterialConsumtion", parameters,
            commandType: CommandType.StoredProcedure, commandTimeout: 300);
        return rows.Select(r => new RawMaterialConsumptionRow
        {
            Invoice = r.Invoice ?? string.Empty,
            SaleDT = r.SaleDT,
            RawMaterialId = r.RawMaterialId,
            RawMaterialName = (r.RawMaterialName ?? string.Empty).Trim(),
            GroupName = r.GroupName ?? string.Empty,
            UnitName = r.UnitName ?? string.Empty,
            SaleItemName = (r.SaleItemName ?? string.Empty).Trim(),
            SaleItemGroup = r.SaleItemGroup ?? string.Empty,
            RawMaterialSQty = r.RawMaterialSQty ?? 0,
            RawMaterialRQty = r.RawMaterialRQty ?? 0,
            RawMaterialCPU = r.RawMaterialCPU ?? 0,
            SaleQty = r.SaleQty ?? 0,
            SaleItemPrice = r.SaleItemPrice ?? 0
        }).ToList();
    }

    // Legacy: GetItemwiseSaleDataNonInventory(start, end, "ALL", "ALL", "-1", -1).
    public async Task<List<NonInventorySaleRow>> GetNonInventorySalesAsync(DateTime fromDate, DateTime toDate, int kitchenId)
    {
        var parameters = new DynamicParameters();
        parameters.Add("@StartDate", fromDate.Date, DbType.DateTime);
        parameters.Add("@EndDate", toDate.Date, DbType.DateTime);
        parameters.Add("@Category", "ALL", DbType.String, size: 50);
        parameters.Add("@Product", "ALL", DbType.String, size: 50);
        parameters.Add("@Department", kitchenId.ToString(), DbType.String, size: 50);
        parameters.Add("@ServiceType", -1, DbType.Int32);

        using var db = _connectionFactory.CreateConnection();
        var rows = await db.QueryAsync<NonInventoryProcRow>("dbo.SP_GetItemWiseSaleReportNonInventory", parameters,
            commandType: CommandType.StoredProcedure, commandTimeout: 300);
        return rows.Select(r => new NonInventorySaleRow
        {
            ItemId = r.Item_id ?? string.Empty,
            ItemName = (r.ItemName ?? string.Empty).Trim(),
            CategoryName = r.CategoryName ?? string.Empty,
            RPU = r.RPU ?? 0,
            SaleQty = r.SaleQty ?? 0,
            DiscAmount = r.DiscAmount ?? 0,
            ServiceCharge = r.serviceCharge ?? 0,
            Vat = r.vat ?? 0,
            SaleAmount = r.SaleAmount ?? 0
        }).ToList();
    }

    // Legacy ReceiveReportRestuarantController.OpenReceiveDetilasReport / OpenReceiveSummaryReport / OpenReceiveSummaryReportSupplier.
    public async Task<RawMaterialReceiveReport> GetRawMaterialReceiveAsync(RawMaterialReceiveReportRequest request)
    {
        var from = request.FromDate!.Value.Date;
        var to = request.ToDate!.Value.Date;
        var report = new RawMaterialReceiveReport { Type = request.Type };
        using var db = _connectionFactory.CreateConnection();

        if (request.Type == ReceiveReportType.SupplierSummary)
        {
            // Compares RawMeterialGroup.GroupID (the code) as text, like GetRawMaterialConsumtion: the code is passed.
            var p = new DynamicParameters();
            p.Add("@SupplierId", request.SupplierId.ToString(), DbType.String, size: 50);
            p.Add("@FromDate", SqlDate(from), DbType.String, size: 50);
            p.Add("@ToDate", SqlDate(to), DbType.String, size: 50);
            p.Add("@RawMaterialGroup", await GroupCodeAsync(db, request.GroupId), DbType.String, size: 50);
            p.Add("@RawMaterialId", request.RawMaterialId.ToString(), DbType.String, size: 50);
            var rows = await db.QueryAsync<ReceiveSupplierProcRow>("dbo.SP_ReportRawMaterialRcvSummarySupplier", p,
                commandType: CommandType.StoredProcedure, commandTimeout: 300);
            report.Suppliers = rows.Select(r => new RawMaterialReceiveSupplierRow
            {
                SupplierId = r.RawMeterialID,
                SupplierName = (r.Name ?? string.Empty).Trim(),
                ItemTotalAmt = r.ItemTotalAmt ?? 0
            }).ToList();
            return report;
        }

        var parameters = new DynamicParameters();
        parameters.Add("@SupplierId", request.SupplierId.ToString(), DbType.String, size: 50);
        parameters.Add("@GroupId", request.GroupId.ToString(), DbType.String, size: 50);
        parameters.Add("@RawMaterialId", request.RawMaterialId.ToString(), DbType.String, size: 50);
        parameters.Add("@FromDate", SqlDate(from), DbType.String, size: 50);

        if (request.Type == ReceiveReportType.Summary)
        {
            // The summary uses RecDT BETWEEN @FromDate AND @ToDate, and about 1 receive line in 26 has a time of day:
            // the end of the day is passed so the summary covers the same lines as the details (legacy dropped them).
            parameters.Add("@ToDate", SqlDate(to) + " 23:59:59.997", DbType.String, size: 50);
            var rows = await db.QueryAsync<ReceiveProcRow>("dbo.SP_ReportRawMaterialRcvSummary", parameters,
                commandType: CommandType.StoredProcedure, commandTimeout: 300);
            report.Summary = rows.Select(r => new RawMaterialReceiveSummaryRow
            {
                RawMeterialID = r.RawMeterialID,
                Name = (r.Name ?? string.Empty).Trim(),
                GroupName = r.GroupName ?? string.Empty,
                UnitName = r.UnitName ?? string.Empty,
                SupplierName = (r.SupplierName ?? string.Empty).Trim(),
                CPU = r.CPU ?? 0,
                QtyRec = r.QtyRec ?? 0,
                BonusQty = r.BonusQty ?? 0,
                ItemTotalAmt = r.ItemTotalAmt ?? 0
            }).ToList();
            return report;
        }

        // Details: the procedure converts the dates with style 101 and stops before the day after @ToDate.
        parameters.Add("@ToDate", SqlDate(to), DbType.String, size: 50);
        var details = await db.QueryAsync<ReceiveProcRow>("dbo.SP_ReportRawMaterialRcvDetails", parameters,
            commandType: CommandType.StoredProcedure, commandTimeout: 300);
        report.Details = details.Select(r => new RawMaterialReceiveDetailRow
        {
            ChallanNo = r.ChallanNo ?? string.Empty,
            Ref = r.Ref ?? string.Empty,
            RecDT = r.RecDT,
            RawMeterialID = r.RawMeterialID,
            Name = (r.Name ?? string.Empty).Trim(),
            GroupName = r.GroupName ?? string.Empty,
            UnitName = r.UnitName ?? string.Empty,
            SupplierName = (r.SupplierName ?? string.Empty).Trim(),
            ExpireDate = r.ExpireDate,
            CPU = r.CPU ?? 0,
            QtyRec = r.QtyRec ?? 0,
            BonusQty = r.BonusQty ?? 0,
            AddCost = r.addCost ?? 0,
            ItemTotalAmt = r.ItemTotalAmt ?? 0,
            RowType = r.RowType ?? "RECEIVE"
        }).ToList();
        return report;
    }

    /// <summary>yyyyMMdd: read the same by SQL Server under any language / DATEFORMAT (also with style 101).</summary>
    private static string SqlDate(DateTime date) => date.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>RawMeterialGroup.GroupID (code, e.g. "004") of a group ID; -1 stays "all".</summary>
    private static async Task<string> GroupCodeAsync(IDbConnection db, int groupId) =>
        groupId == -1
            ? "-1"
            : await db.ExecuteScalarAsync<string?>("SELECT GroupID FROM dbo.RawMeterialGroup WHERE ID = @groupId", new { groupId }) ?? groupId.ToString();

    private sealed class ReceiveProcRow
    {
        public string? ChallanNo { get; set; }
        public string? Ref { get; set; }
        public DateTime? RecDT { get; set; }
        public int RawMeterialID { get; set; }
        public decimal? CPU { get; set; }
        public decimal? QtyRec { get; set; }
        public DateTime? ExpireDate { get; set; }
        public decimal? BonusQty { get; set; }
        public decimal? addCost { get; set; }
        public decimal? ItemTotalAmt { get; set; }
        public string? Name { get; set; }
        public string? UnitName { get; set; }
        public string? GroupName { get; set; }
        public string? SupplierName { get; set; }
        public string? RowType { get; set; }
    }

    private sealed class ReceiveSupplierProcRow
    {
        public int RawMeterialID { get; set; }
        public string? Name { get; set; }
        public decimal? ItemTotalAmt { get; set; }
    }

    // Legacy DamageLostReportRestuarantController.btnPrepare_Click: SP_ReportRawMaterialDML for Details and Summary alike.
    public async Task<List<DamageLostRow>> GetDamageLostAsync(DamageLostReportRequest request)
    {
        var parameters = new DynamicParameters();
        parameters.Add("@SupplierId", request.SupplierId.ToString(), DbType.String, size: 50);
        parameters.Add("@GroupId", request.GroupId.ToString(), DbType.String, size: 50);
        parameters.Add("@RawMaterialId", request.RawMaterialId.ToString(), DbType.String, size: 50);
        parameters.Add("@FromDate", SqlDate(request.FromDate!.Value), DbType.String, size: 50);
        // ReturnDate BETWEEN @FromDate AND @ToDate: the end of the day, so a line saved with a time is not dropped.
        parameters.Add("@ToDate", SqlDate(request.ToDate!.Value) + " 23:59:59.997", DbType.String, size: 50);

        using var db = _connectionFactory.CreateConnection();
        var rows = (await db.QueryAsync<DamageLostProcRow>("dbo.SP_ReportRawMaterialDML", parameters,
            commandType: CommandType.StoredProcedure, commandTimeout: 300)).ToList();

        // The procedure labels the quantity with the recipe unit although it converts it to the purchase unit.
        var units = await UnitNamesAsync(db, rows.Select(r => r.UnitId));

        return rows.Select(r => new DamageLostRow
        {
            ChallanNo = r.ChallanNo ?? string.Empty,
            ReturnDate = r.ReturnDate,
            RawMeterialID = r.RawMeterialID,
            Name = (r.Name ?? string.Empty).Trim(),
            GroupName = r.GroupName ?? string.Empty,
            UnitName = r.UnitId.HasValue && units.TryGetValue(r.UnitId.Value, out var unit) ? unit : r.UnitName ?? string.Empty,
            SupplierName = (r.SupplierName ?? string.Empty).Trim(),
            ExpireDate = r.ExpireDate,
            ReturnStockCPU = r.ReturnStockCPU ?? 0,
            DamgeQty = r.DamgeQty ?? 0,
            Remarks = (r.Remarks ?? string.Empty).Trim()
        }).ToList();
    }

    // Legacy SupplierReturnReportController.btnPrepare_Click: SP_ReportRawMaterialReturn for Details and Summary alike.
    public async Task<List<SupplierReturnRow>> GetSupplierReturnsAsync(SupplierReturnReportRequest request)
    {
        var parameters = new DynamicParameters();
        parameters.Add("@SupplierId", request.SupplierId.ToString(), DbType.String, size: 50);
        parameters.Add("@GroupId", request.GroupId.ToString(), DbType.String, size: 50);
        parameters.Add("@RawMaterialId", request.RawMaterialId.ToString(), DbType.String, size: 50);
        parameters.Add("@FromDate", SqlDate(request.FromDate!.Value), DbType.String, size: 50);
        parameters.Add("@ToDate", SqlDate(request.ToDate!.Value) + " 23:59:59.997", DbType.String, size: 50);

        using var db = _connectionFactory.CreateConnection();
        var rows = (await db.QueryAsync<SupplierReturnProcRow>("dbo.SP_ReportRawMaterialReturn", parameters,
            commandType: CommandType.StoredProcedure, commandTimeout: 300)).ToList();
        var units = await UnitNamesAsync(db, rows.Select(r => r.UnitId));

        return rows.Select(r => new SupplierReturnRow
        {
            ReturnChallanNo = r.ReturnChallanNo ?? string.Empty,
            ChallanSL = r.ChallanSL ?? string.Empty,
            ReturnDate = r.ReturnDate,
            RawMeterialID = r.RawMeterialID,
            Name = (r.Name ?? string.Empty).Trim(),
            GroupName = r.GroupName ?? string.Empty,
            UnitName = r.UnitId.HasValue && units.TryGetValue(r.UnitId.Value, out var unit) ? unit : r.UnitName ?? string.Empty,
            SupplierName = (r.SupplierName ?? string.Empty).Trim(),
            ExpireDate = r.ExpireDate,
            ReturnStockCPU = r.ReturnStockCPU ?? 0,
            ReturnQty = r.ReturnQty ?? 0,
            Remarks = (r.Remarks ?? string.Empty).Trim()
        }).ToList();
    }

    /// <summary>UnitType names by ID (the procedures name the recipe unit although they convert to the purchase unit).</summary>
    private static async Task<Dictionary<int, string>> UnitNamesAsync(IDbConnection db, IEnumerable<int?> ids)
    {
        var unitIds = ids.Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        if (unitIds.Count == 0)
        {
            return new Dictionary<int, string>();
        }
        var units = await db.QueryAsync<(int Id, string Name)>("SELECT ID, ISNULL(UnitName, '') FROM dbo.UnitType WHERE ID IN @unitIds", new { unitIds });
        return units.ToDictionary(u => u.Id, u => u.Name);
    }

    private const string WarehouseShopId = "9999";

    // Legacy sp_getPeriodicalStockReport / sp_getPeriodicalStockReportKitchen: same sources and signs, but the date
    // windows are half-open ([From, To+1) and [To+1, ...)) so movements stamped with a time of day (kitchen
    // ReceivedDate) and today's movements are counted; the procedures' NVARCHAR(12) dates can't carry that.
    private const string PeriodicalWarehouseMaterialsSql = @"
SELECT r.ID AS RawMeterialId, r.Name, ISNULL(g.GroupName, '') AS GroupName, ISNULL(u.UnitName, '') AS UnitName,
       ISNULL(rs.BAL_QTY / NULLIF(r.ConversionRate, 0), 0) AS CurrentQty,
       ISNULL(h.CPU_AVG, rs.CPU) AS CPU
FROM dbo.RawMaterialStock rs
    INNER JOIN dbo.RawMeterial r ON r.ID = rs.RawMeterialId
    LEFT JOIN dbo.UnitType u ON u.ID = r.UnitTypeID
    LEFT JOIN dbo.RawMeterialGroup g ON g.ID = r.GroupID
    OUTER APPLY (SELECT TOP 1 rc.CPU_AVG FROM dbo.RawMaterialReceiving rc
                 WHERE rc.RawMeterialID = r.ID AND rc.RecDT < @ToNext ORDER BY rc.RecDT DESC, rc.ID DESC) h
WHERE (@GroupId = -1 OR r.GroupID = @GroupId) AND (@RawMaterialId = -1 OR r.ID = @RawMaterialId);";

    private const string PeriodicalKitchenMaterialsSql = @"
WITH Kitchen AS (SELECT RawMeterialId, SUM(BAL_QTY) AS BalQty FROM dbo.RawMaterialStockKitchen WHERE ShopId = @Shop GROUP BY RawMeterialId)
SELECT r.ID AS RawMeterialId, r.Name, ISNULL(g.GroupName, '') AS GroupName, ISNULL(u.UnitName, '') AS UnitName,
       ISNULL(k.BalQty / NULLIF(r.ConversionRate, 0), 0) AS CurrentQty,
       ISNULL(rs.CPU, 0) AS CPU
FROM Kitchen k
    INNER JOIN dbo.RawMeterial r ON r.ID = k.RawMeterialId
    LEFT JOIN dbo.UnitType u ON u.ID = r.UnitTypeID
    LEFT JOIN dbo.RawMeterialGroup g ON g.ID = r.GroupID
    LEFT JOIN dbo.RawMaterialStock rs ON rs.RawMeterialId = r.ID
WHERE (@GroupId = -1 OR r.GroupID = @GroupId) AND (@RawMaterialId = -1 OR r.ID = @RawMaterialId);";

    // Kind: R received, I issued, IR issue returned, D damaged, S returned, B count adjustment (signed).
    // Divide = 1 when the quantity is in recipe units (divided by the conversion rate, as the procedures do).
    private const string PeriodicalWarehouseMovesSql = @"
SELECT RawMeterialID AS RawMaterialId, 'R' AS Kind, RecDT AS MoveDate, QtyRec + BonusQty AS Qty, 0 AS Divide FROM dbo.RawMaterialReceiving WHERE RecDT >= @From
UNION ALL SELECT RawMaterialId, 'I', IssueDate, IssueQty, 1 FROM dbo.RawMaterialKitchenIssueRcv WHERE IssueDate >= @From
UNION ALL SELECT RawMaterialId, 'IR', RtnDate, RtnQty, 1 FROM dbo.RawMaterialKitchenReturn WHERE RtnDate >= @From
UNION ALL SELECT RawMeterialID, 'D', EntryDate, DamgeQty, 1 FROM dbo.RawMaterialDML WHERE EntryDate >= @From
UNION ALL SELECT RawMeterialID, 'S', EntryDate, ReturnQty, 1 FROM dbo.RawMaterialReturn WHERE EntryDate >= @From
UNION ALL SELECT RawMeterialId, 'B', CreateDate, ImbalanceQty, 1 FROM dbo.RawMaterialStockReconsilation WHERE CreateDate >= @From AND ShopId = @Kitchen";

    private const string PeriodicalKitchenMovesSql = @"
SELECT RawMaterialId, 'R' AS Kind, ReceivedDate AS MoveDate, ReceivedQty AS Qty, 1 AS Divide FROM dbo.RawMaterialKitchenIssueRcv WHERE ReceivedDate >= @From AND KitchenId = @Kitchen
UNION ALL SELECT RawMaterialId, 'I', SaleDT, RawMaterialSQty, 1 FROM dbo.SaleRawMaterial WHERE SaleDT >= @From AND Department = @Shop
UNION ALL SELECT RawMaterialId, 'IR', SaleDT, RawMaterialRQty, 1 FROM dbo.SaleRawMaterial WHERE SaleDT >= @From AND Department = @Shop
UNION ALL SELECT RawMaterialId, 'S', RtnDate, RtnQty, 1 FROM dbo.RawMaterialKitchenReturn WHERE RtnDate >= @From AND KitchenId = @Kitchen
UNION ALL SELECT RawMeterialId, 'B', CreateDate, ImbalanceQty, 1 FROM dbo.RawMaterialStockReconsilation WHERE CreateDate >= @From AND ShopId = @Kitchen";

    public async Task<List<PeriodicalStockRow>> GetPeriodicalStockAsync(PeriodicalStockReportRequest request)
    {
        var warehouse = request.LocationId == 9999;
        var parameters = new
        {
            request.GroupId,
            request.RawMaterialId,
            Kitchen = request.LocationId,
            Shop = request.LocationId.ToString(CultureInfo.InvariantCulture),
            From = request.FromDate!.Value.Date,
            ToNext = request.ToDate!.Value.Date.AddDays(1)
        };
        var movesSql = $@"
SELECT m.RawMaterialId, m.Kind, CAST(CASE WHEN m.MoveDate < @ToNext THEN 1 ELSE 0 END AS bit) AS InPeriod,
       SUM(CASE WHEN m.Divide = 1 THEN ISNULL(m.Qty / NULLIF(r.ConversionRate, 0), 0) ELSE m.Qty END) AS Qty
FROM ({(warehouse ? PeriodicalWarehouseMovesSql : PeriodicalKitchenMovesSql)}) m
    INNER JOIN dbo.RawMeterial r ON r.ID = m.RawMaterialId
WHERE (@GroupId = -1 OR r.GroupID = @GroupId) AND (@RawMaterialId = -1 OR r.ID = @RawMaterialId)
GROUP BY m.RawMaterialId, m.Kind, CASE WHEN m.MoveDate < @ToNext THEN 1 ELSE 0 END;";

        using var db = _connectionFactory.CreateConnection();
        var materials = (await db.QueryAsync<PeriodicalMaterial>(warehouse ? PeriodicalWarehouseMaterialsSql : PeriodicalKitchenMaterialsSql,
            parameters, commandTimeout: 300)).ToList();
        var moves = (await db.QueryAsync<PeriodicalMove>(movesSql, parameters, commandTimeout: 300))
            .ToLookup(m => (m.RawMaterialId, m.InPeriod));

        var rows = new List<PeriodicalStockRow>(materials.Count);
        foreach (var material in materials)
        {
            var period = PeriodicalTotals.From(moves[(material.RawMeterialId, true)]);
            var after = PeriodicalTotals.From(moves[(material.RawMeterialId, false)]);
            var closing = (material.CurrentQty ?? 0) - after.Net;
            rows.Add(new PeriodicalStockRow
            {
                RawMeterialId = material.RawMeterialId,
                Name = (material.Name ?? string.Empty).Trim(),
                GroupName = material.GroupName ?? string.Empty,
                UnitName = material.UnitName ?? string.Empty,
                Received = period.Received,
                Issued = period.Issued,
                IssueReturned = period.IssueReturned,
                Damaged = period.Damaged,
                Returned = period.Returned,
                Gain = period.Gain,
                Loss = period.Loss,
                Closing = closing,
                Opening = closing - period.Net,
                CPU = material.CPU ?? 0
            });
        }
        return rows;
    }

    private sealed class PeriodicalMaterial
    {
        public int RawMeterialId { get; set; }
        public string? Name { get; set; }
        public string? GroupName { get; set; }
        public string? UnitName { get; set; }
        public decimal? CurrentQty { get; set; }
        public decimal? CPU { get; set; }
    }

    private sealed class PeriodicalMove
    {
        public int RawMaterialId { get; set; }
        public string Kind { get; set; } = string.Empty;
        public bool InPeriod { get; set; }
        public decimal? Qty { get; set; }
    }

    private sealed record PeriodicalTotals(decimal Received, decimal Issued, decimal IssueReturned, decimal Damaged, decimal Returned, decimal Gain, decimal Loss)
    {
        public decimal Net => Received - Issued + IssueReturned - Damaged - Returned + Gain - Loss;

        public static PeriodicalTotals From(IEnumerable<PeriodicalMove> moves)
        {
            var byKind = moves.ToDictionary(m => m.Kind, m => m.Qty ?? 0);
            decimal Get(string kind) => byKind.TryGetValue(kind, out var qty) ? qty : 0;
            var adjustment = Get("B");
            return new PeriodicalTotals(Get("R"), Get("I"), Get("IR"), Get("D"), Get("S"),
                adjustment > 0 ? adjustment : 0, adjustment < 0 ? -adjustment : 0);
        }
    }

    private sealed class SupplierReturnProcRow
    {
        public string? ReturnChallanNo { get; set; }
        public string? ChallanSL { get; set; }
        public DateTime? ReturnDate { get; set; }
        public int RawMeterialID { get; set; }
        public decimal? ReturnStockCPU { get; set; }
        public decimal? ReturnQty { get; set; }
        public DateTime? ExpireDate { get; set; }
        public int? UnitId { get; set; }
        public string? Remarks { get; set; }
        public string? Name { get; set; }
        public string? UnitName { get; set; }
        public string? GroupName { get; set; }
        public string? SupplierName { get; set; }
    }

    private sealed class DamageLostProcRow
    {
        public string? ChallanNo { get; set; }
        public DateTime? ReturnDate { get; set; }
        public int RawMeterialID { get; set; }
        public decimal? ReturnStockCPU { get; set; }
        public decimal? DamgeQty { get; set; }
        public DateTime? ExpireDate { get; set; }
        public int? UnitId { get; set; }
        public string? Remarks { get; set; }
        public string? Name { get; set; }
        public string? UnitName { get; set; }
        public string? GroupName { get; set; }
        public string? SupplierName { get; set; }
    }

    private sealed class RawMaterialConsumptionProcRow
    {
        public string? Invoice { get; set; }
        public DateTime? SaleDT { get; set; }
        public int RawMaterialId { get; set; }
        public string? RawMaterialName { get; set; }
        public string? GroupName { get; set; }
        public string? UnitName { get; set; }
        public string? SaleItemName { get; set; }
        public decimal? RawMaterialSQty { get; set; }
        public decimal? RawMaterialRQty { get; set; }
        public decimal? RawMaterialCPU { get; set; }
        public decimal? SaleQty { get; set; }
        public decimal? SaleItemPrice { get; set; }
        public string? SaleItemGroup { get; set; }
    }

    private sealed class NonInventoryProcRow
    {
        public string? Item_id { get; set; }
        public string? ItemName { get; set; }
        public string? CategoryName { get; set; }
        public decimal? RPU { get; set; }
        public decimal? SaleQty { get; set; }
        public decimal? SaleAmount { get; set; }
        public decimal? serviceCharge { get; set; }
        public decimal? vat { get; set; }
        public decimal? DiscAmount { get; set; }
    }

    /// <summary>The procedures' column names (they return more columns; the rest are ignored).</summary>
    private sealed class RawMaterialStockProcRow
    {
        public DateTime? ExpireDate { get; set; }
        public string? ShopId { get; set; }
        public int RawMeterialId { get; set; }
        public decimal? CPU { get; set; }
        public decimal? RcvQty { get; set; }
        public decimal? BonusQty { get; set; }
        public decimal? SalesQty { get; set; }
        public decimal? SalesRQty { get; set; }
        public decimal? SupRetQty { get; set; }
        public decimal? DMLQty { get; set; }
        public decimal? BAL_QTY { get; set; }
        public decimal? BalanceValue { get; set; }
        public decimal? WoffQty { get; set; }
        public decimal? WonQty { get; set; }
        public string? UnitName { get; set; }
        public string? Name { get; set; }
        public string? DepartmentName { get; set; }
    }
}
