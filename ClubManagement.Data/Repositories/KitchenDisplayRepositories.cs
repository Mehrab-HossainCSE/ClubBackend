using System.Data;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy KOTProcessingRepository.SelectAll(UserId) / UpdateStatus and SaleRepositories.SelectForVoidFromKitchen.
/// A line belongs to a kitchen when its item's Department is the kitchen, or, for the open item 9999, when the sale
/// line's own Department is. Items.Department is text holding the kitchen id, so it is compared as text (the legacy
/// join converted it to a number). Sale has no index on KOT: the lines are read with KOT IN (open KOTs), which reads
/// Sale once, instead of a join.
/// </summary>
public class KitchenDisplayRepository : IKitchenDisplayRepository
{
    private const string InKitchen = @"((s.Item_id <> '9999' AND i.Department = @KitchenText) OR (s.Item_id = '9999' AND s.Department = @KitchenId))";

    private readonly IDbConnectionFactory _connectionFactory;

    public KitchenDisplayRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<int?> GetUserKitchenAsync(string userId)
    {
        using var db = _connectionFactory.CreateConnection();
        var id = await db.ExecuteScalarAsync<int?>("SELECT TOP 1 KitchenId FROM dbo.UsersSM WHERE userid = @UserId", new { UserId = userId });
        return id > 0 ? id : null;
    }

    public async Task<List<LookupDto>> GetKitchensAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<LookupDto>("SELECT ID AS Id, ISNULL(DepartmentName, '') AS Name FROM dbo.Department ORDER BY DepartmentName")).ToList();
    }

    // SelectAll: KOTs NEW/PROCESSING/COMPLETE whose ServeDate is yesterday or today; then each KOT's kitchen lines
    // with Qty = SQty - rQty, or 0 for an item with options whose own line has no option.
    public async Task<(List<KotRow> Kots, List<KotLineRow> Lines)> GetOpenKotsAsync(int kitchenId, DateTime today)
    {
        var sql = $@"
SELECT KOT AS Kot, KOTStatus AS KotStatus, OrderFrom, ServeDate
FROM   dbo.KOTProcessing
WHERE  KOTStatus IN ('NEW', 'PROCESSING', 'COMPLETE') AND ServeDate >= @From AND ServeDate < @To;

SELECT s.KOT AS Kot, s.SalesID AS SalesId, s.Invoice, s.Item_id AS ItemId, s.OptionsID AS OptionsId, s.AddonsID AS AddonsId,
       s.ItemName, ISNULL(s.SQty, 0) AS SQty, ISNULL(s.rQty, 0) AS RQty, i.IsOptionsAvailable,
       s.Area, s.TblNo, s.PrvCusID AS PrvCusId
FROM   dbo.Sale s
LEFT   JOIN dbo.Items i ON i.Item_id = s.Item_id
WHERE  s.KOT IN (SELECT KOT FROM dbo.KOTProcessing
                 WHERE KOTStatus IN ('NEW', 'PROCESSING', 'COMPLETE') AND ServeDate >= @From AND ServeDate < @To)
  AND  {InKitchen}
ORDER  BY s.KOT, s.SalesID;";
        using var db = _connectionFactory.CreateConnection();
        using var grid = await db.QueryMultipleAsync(sql, new
        {
            From = today.Date.AddDays(-1),
            To = today.Date.AddDays(1),
            KitchenId = kitchenId,
            KitchenText = kitchenId.ToString()
        });
        var kots = (await grid.ReadAsync<KotRow>()).ToList();
        var lines = (await grid.ReadAsync<KotLineRow>()).ToList();
        return (kots, lines);
    }

    public async Task<List<KotHeaderRow>> GetHeadersAsync(IReadOnlyCollection<string> invoices)
    {
        if (invoices.Count == 0) return new();
        const string sql = @"
SELECT ss.Invoice, ss.SaleDT, sc.ServiceName
FROM   dbo.SSummary ss
LEFT   JOIN dbo.ServiceCharge sc ON sc.ID = ss.ServiceChargeId
WHERE  ss.Invoice IN @Invoices";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<KotHeaderRow>(sql, new { Invoices = invoices })).ToList();
    }

    public async Task<List<MemberNameRow>> GetMembersAsync(IReadOnlyCollection<string> prvCusIds)
    {
        if (prvCusIds.Count == 0) return new();
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<MemberNameRow>(
            "SELECT PrvCusID AS PrvCusId, MembershipNo, CusName FROM dbo.Customer WHERE PrvCusID IN @Ids", new { Ids = prvCusIds })).ToList();
    }

    public async Task<string?> GetKotStatusAsync(string kot)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<string?>("SELECT KOTStatus FROM dbo.KOTProcessing WHERE KOT = @Kot", new { Kot = kot });
    }

    // UpdateStatus: update KOTProcessing.KOTStatus; insert KOTProcessingHistory. Only from the status the card showed.
    public async Task<KotAdvanceStatus> AdvanceAsync(string kot, string fromStatus, string toStatus, int kitchenId, string userId)
    {
        var sql = $@"
SET XACT_ABORT ON;
BEGIN TRAN;
-- The KOT must have a line in this kitchen (every live KOT has its SSummary row, which finds the invoice quickly).
IF NOT EXISTS (SELECT 1 FROM dbo.Sale s LEFT JOIN dbo.Items i ON i.Item_id = s.Item_id
               WHERE s.Invoice IN (SELECT Invoice FROM dbo.SSummary WHERE KOT = @Kot) AND s.KOT = @Kot AND {InKitchen})
BEGIN ROLLBACK; SELECT 1; RETURN; END

UPDATE dbo.KOTProcessing SET KOTStatus = @To WHERE KOT = @Kot AND KOTStatus = @From;
IF @@ROWCOUNT = 0
BEGIN ROLLBACK; SELECT 1; RETURN; END

INSERT INTO dbo.KOTProcessingHistory (KOT, KOTStatus, StatusTime, UserId) VALUES (@Kot, @To, GETDATE(), @UserId);
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        return (KotAdvanceStatus)await db.QuerySingleAsync<int>(sql, new
        {
            Kot = kot, From = fromStatus, To = toStatus, UserId = userId, KitchenId = kitchenId, KitchenText = kitchenId.ToString()
        });
    }

    public async Task<string?> GetKotInvoiceAsync(string kot, int kitchenId)
    {
        // SSummary.KOT finds the invoice without reading all of Sale; the Sale check keeps it to this kitchen.
        var sql = $@"
SELECT TOP 1 s.Invoice
FROM   dbo.Sale s
LEFT   JOIN dbo.Items i ON i.Item_id = s.Item_id
WHERE  s.Invoice IN (SELECT Invoice FROM dbo.SSummary WHERE KOT = @Kot) AND s.KOT = @Kot AND {InKitchen}";
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<string?>(sql, new { Kot = kot, KitchenId = kitchenId, KitchenText = kitchenId.ToString() });
    }

    // SelectForVoidFromKitchen: the invoice's lines in the kitchen with rQty = 0.
    public async Task<List<KitchenVoidLineRow>> GetVoidLinesAsync(string invoice, int kitchenId)
    {
        var sql = $@"
SELECT s.Invoice, s.Item_id AS ItemId, ISNULL(s.ItemSL, 0) AS ItemSl, ISNULL(s.OptionsID, '') AS OptionsId, ISNULL(s.AddonsID, '') AS AddonsId,
       s.ItemName, ISNULL(s.SQty, 0) AS SQty, ISNULL(s.rQty, 0) AS RQty, s.CounterID AS CounterId, s.UserId, s.PrvCusID AS PrvCusId
FROM   dbo.Sale s
LEFT   JOIN dbo.Items i ON i.Item_id = s.Item_id
WHERE  s.Invoice = @Invoice AND ISNULL(s.rQty, 0) = 0 AND {InKitchen}
ORDER  BY s.SalesID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<KitchenVoidLineRow>(sql, new { Invoice = invoice, KitchenId = kitchenId, KitchenText = kitchenId.ToString() })).ToList();
    }
}

/// <summary>Legacy ItemRepositories.SelectForKitchenHold / UpdateActiveInActive: Items.IsActive 'Y' (Active) or 'N' (Hold).</summary>
public class ItemOrderHoldRepository : IItemOrderHoldRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public ItemOrderHoldRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<List<ItemHoldDto>> GetItemsAsync()
    {
        const string sql = @"
SELECT Item_id AS ItemId, ISNULL(Item_name, '') AS ItemName,
       CAST(CASE WHEN IsActive = 'Y' THEN 1 ELSE 0 END AS bit) AS IsActive
FROM   dbo.Items
ORDER  BY Item_name, Item_id";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<ItemHoldDto>(sql)).ToList();
    }

    public async Task<List<string>> SaveAsync(IReadOnlyList<ItemHoldChange> changes)
    {
        using var db = _connectionFactory.CreateConnection();
        db.Open();
        using var tx = db.BeginTransaction();
        var missing = new List<string>();
        foreach (var c in changes)
        {
            var n = await db.ExecuteAsync("UPDATE dbo.Items SET IsActive = @Flag WHERE Item_id = @ItemId",
                new { c.ItemId, Flag = c.IsActive ? "Y" : "N" }, tx);
            if (n == 0) missing.Add(c.ItemId);
        }
        if (missing.Count > 0)
        {
            tx.Rollback();
            return missing;
        }
        tx.Commit();
        return missing;
    }
}
