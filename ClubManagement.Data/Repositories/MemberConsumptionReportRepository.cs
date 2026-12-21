using System.Data;
using System.Globalization;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Member Wise Consumption Report (legacy FrmMemberWiseConsumptionController, R033). The non-inventory list calls the
/// WinForms report's procedure; the raw materials use ConsumptionSql, the same logic as GetRawMaterialConsumtionMemberWise.
/// </summary>
public class MemberConsumptionReportRepository : IMemberConsumptionReportRepository
{
    /// <summary>
    /// GetRawMaterialConsumtionMemberWise with the same rows, joined on columns. The procedure matches sale lines by
    /// Item_id + Invoice + price glued into one text, which no index serves: 31 s for two days on live, no answer in
    /// 60 s for one member's month. Its unused pre-production part is left out. Reads only (temp tables aside).
    /// </summary>
    private const string ConsumptionSql = @"
SELECT Invoice, Item_id, CONVERT(NVARCHAR(50), RPU) AS RpuText, COUNT(1) AS Lines
INTO #item_c
FROM dbo.Sale
WHERE SaleDT >= @From AND SaleDT < @ToNext
  AND (Department = @Department OR @Department = -1)
  AND (PrvCusID = @PrvCusId OR @PrvCusId = 'ALL')
GROUP BY Invoice, Item_id, RPU;

SELECT Invoice, Item_id, Department, OptionsID, AddonsID, SUM(SQty) AS SQty, SUM(rQty) AS rQty, MAX(RPU) AS RPU
INTO #i_sal
FROM (
    SELECT s.Invoice, s.Item_id, s.Department, s.SQty, s.rQty, s.OptionsID, s.AddonsID, s.RPU
    FROM dbo.Sale s
    WHERE EXISTS (SELECT 1 FROM #item_c c WHERE c.Lines = 1 AND c.Invoice = s.Invoice AND c.Item_id = s.Item_id
                  AND c.RpuText = CONVERT(NVARCHAR(50), s.RPU))
      AND (s.Department = @Department OR @Department = -1)
    UNION
    SELECT s.Invoice, s.Item_id, s.Department, SUM(s.SQty), SUM(s.rQty), s.OptionsID, s.AddonsID, s.RPU
    FROM dbo.Sale s
    WHERE EXISTS (SELECT 1 FROM #item_c c WHERE c.Lines > 1 AND c.Invoice = s.Invoice AND c.Item_id = s.Item_id
                  AND c.RpuText = CONVERT(NVARCHAR(50), s.RPU))
      AND (s.Department = @Department OR @Department = -1)
      AND s.OptionsID <> ''
    GROUP BY s.Invoice, s.Item_id, s.Department, s.OptionsID, s.AddonsID, s.RPU
) a
GROUP BY Invoice, Item_id, Department, AddonsID, OptionsID;

WITH sales AS (
    SELECT DISTINCT sr.Invoice, sr.SaleDT, sr.RawMaterialId, r.Name AS RawMaterialName, g.GroupName, u.UnitName,
        CASE WHEN sr.OptionsID = '' AND sr.AddonsID = '' THEN (SELECT Item_name FROM dbo.Items WHERE Items.Item_id = sr.Item_id)
             WHEN sr.OptionsID <> '' AND sr.AddonsID = '' THEN (SELECT '- ' + OptionsName FROM dbo.Options WHERE Options.OptionsID = sr.OptionsID)
             WHEN sr.AddonsID <> '' AND sr.OptionsID = '' THEN (SELECT '+ ' + AddonsName FROM dbo.AddonsSetup WHERE AddonsSetup.AddonsID = sr.AddonsID)
        END AS SaleItemName,
        sr.RawMaterialSQty, sr.RawMaterialRQty, sr.OptionsID, sr.AddonsID,
        ((sr.RawMaterialCPU / sr.RawMaterialSQty) * (sr.RawMaterialSQty - sr.RawMaterialRQty)) AS RawMaterialCPU,
        (i.SQty - i.rQty) AS SaleQty, i.RPU AS SaleItemPrice,
        CASE WHEN sr.OptionsID = '' AND sr.AddonsID = '' THEN 'Item'
             WHEN sr.OptionsID <> '' THEN 'Option'
             WHEN sr.AddonsID <> '' THEN 'Addons' END AS SaleItemGroup,
        ROW_NUMBER() OVER (PARTITION BY sr.Invoice, sr.Item_id, sr.OptionsID, sr.AddonsID ORDER BY sr.RawMaterialId) AS RowNum
    FROM #i_sal i
    INNER JOIN dbo.SaleRawMaterial sr ON sr.Invoice = i.Invoice AND sr.Item_id = i.Item_id
        AND sr.Department = i.Department AND sr.OptionsID = i.OptionsID
    INNER JOIN dbo.RawMeterial r ON r.ID = sr.RawMaterialId
    INNER JOIN dbo.RawMeterialGroup g ON g.GroupID = r.GroupID
    INNER JOIN dbo.UnitType u ON u.ID = r.ReceipeUnitTypeId
    WHERE sr.SaleDT >= @From AND sr.SaleDT < @ToNext
      AND (sr.RawMaterialId = @RawMaterialId OR @RawMaterialId = -1)
      AND (sr.Department = @Department OR @Department = -1)
      AND (g.GroupID = @GroupCode OR @GroupCode = '-1')
      AND i.RPU > 0 AND i.SQty > 0
)
SELECT Invoice, SaleDT, RawMaterialId, RawMaterialName, GroupName, UnitName, SaleItemName,
       RawMaterialSQty, RawMaterialRQty, RawMaterialCPU,
       CASE WHEN RowNum = 1 THEN SaleQty ELSE 0 END AS SaleQty,
       CASE WHEN RowNum = 1 AND SaleItemGroup IN ('Item', 'Option') THEN SaleItemPrice ELSE 0 END AS SaleItemPrice,
       SaleItemGroup
FROM sales
ORDER BY Invoice, SaleItemName;";

    private readonly IDbConnectionFactory _connectionFactory;

    public MemberConsumptionReportRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // Legacy CustomerRepositories.SelectAllMasterMember: every master member (active or not), by name.
    public async Task<List<MemberConsumptionReportMember>> GetMasterMembersAsync()
    {
        const string sql = @"
SELECT PrvCusID AS PrvCusId, LTRIM(RTRIM(ISNULL(CusName, ''))) AS CusName,
       ISNULL(MembershipNO, '') AS MembershipNo, ISNULL(CardNo, '') AS CardNo
FROM dbo.Customer
WHERE IsMasterMember = 1 AND PrvCusID IS NOT NULL AND PrvCusID <> ''
ORDER BY CusName";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<MemberConsumptionReportMember>(sql)).ToList();
    }

    public async Task<MemberConsumptionReportMember?> GetMasterMemberAsync(string prvCusId)
    {
        const string sql = @"
SELECT TOP 1 PrvCusID AS PrvCusId, LTRIM(RTRIM(ISNULL(CusName, ''))) AS CusName,
       ISNULL(MembershipNO, '') AS MembershipNo, ISNULL(CardNo, '') AS CardNo
FROM dbo.Customer
WHERE IsMasterMember = 1 AND PrvCusID = @PrvCusId";
        using var db = _connectionFactory.CreateConnection();
        return await db.QueryFirstOrDefaultAsync<MemberConsumptionReportMember>(sql, new { PrvCusId = prvCusId });
    }

    // Legacy: RawMeterialRepository.GetRawMaterialConsumptionReport(group, material, from, to, "", department, PrvCusId).
    public async Task<List<RawMaterialConsumptionRow>> GetConsumptionAsync(DateTime fromDate, DateTime toDate, int groupId, int rawMaterialId, int kitchenId, string prvCusId)
    {
        using var db = _connectionFactory.CreateConnection();

        // The report compares RawMeterialGroup.GroupID (the group code, e.g. "004") as text, while legacy passed
        // the group's ID ("4"), so groups whose code differs from their ID never matched. The code is passed, as in R002.
        var groupCode = groupId == -1
            ? "-1"
            : await db.ExecuteScalarAsync<string?>("SELECT GroupID FROM dbo.RawMeterialGroup WHERE ID = @groupId", new { groupId }) ?? groupId.ToString(CultureInfo.InvariantCulture);

        var rows = await db.QueryAsync<ConsumptionProcRow>(ConsumptionSql, new
        {
            From = fromDate.Date,
            ToNext = toDate.Date.AddDays(1),
            GroupCode = groupCode,
            RawMaterialId = rawMaterialId,
            Department = kitchenId,
            PrvCusId = prvCusId
        }, commandTimeout: 300);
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

    // Legacy: SaleRepositories.GetItemwiseSaleDataNonInventory(start, end, "ALL", "ALL", "-1", -1, PrvCusId).
    public async Task<List<NonInventorySaleRow>> GetNonInventorySalesAsync(DateTime fromDate, DateTime toDate, int kitchenId, string prvCusId)
    {
        var parameters = new DynamicParameters();
        parameters.Add("@StartDate", fromDate.Date, DbType.DateTime);
        parameters.Add("@EndDate", toDate.Date, DbType.DateTime);
        parameters.Add("@Category", "ALL", DbType.String, size: 50);
        parameters.Add("@Product", "ALL", DbType.String, size: 50);
        parameters.Add("@Department", kitchenId.ToString(CultureInfo.InvariantCulture), DbType.String, size: 50);
        parameters.Add("@ServiceType", -1, DbType.Int32);
        parameters.Add("@PrvCusId", prvCusId, DbType.String, size: 20);

        using var db = _connectionFactory.CreateConnection();
        var rows = await db.QueryAsync<NonInventoryProcRow>("dbo.SP_GetItemWiseSaleReportNonInventoryMemberWise", parameters,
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

    /// <summary>The procedures' column names (they return more columns; the rest are ignored).</summary>
    private sealed class ConsumptionProcRow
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
}
