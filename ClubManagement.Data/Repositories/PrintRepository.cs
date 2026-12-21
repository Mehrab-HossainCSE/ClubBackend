using System.Data;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackgroundService;
using Dapper;
using Microsoft.Data.SqlClient;

namespace ClubManagement.Data.Repositories;

/// <summary>The print queue of the legacy print service: the flags IsInvoicePrint and IsPrinted on dbo.Sale.</summary>
public class PrintRepository : IPrintRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public PrintRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IPrintSession?> TryOpenSessionAsync()
    {
        // Not pooled: a pooled connection would keep the lock after it is closed.
        string connectionString;
        using (var template = _connectionFactory.CreateConnection())
        {
            connectionString = new SqlConnectionStringBuilder(template.ConnectionString) { Pooling = false }.ConnectionString;
        }

        var db = new SqlConnection(connectionString);
        try
        {
            await db.OpenAsync();
            var result = await db.ExecuteScalarAsync<int>(@"
DECLARE @Result int;
EXEC @Result = sys.sp_getapplock @Resource = 'ClubManagement.PrintService', @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 0;
SELECT @Result;");
            if (result >= 0)
            {
                return new PrintSession(db);
            }
        }
        catch
        {
            db.Dispose();
            throw;
        }
        db.Dispose();
        return null;
    }

    public async Task<PrintTargets> GetTargetsAsync()
    {
        const string sql = @"
SELECT CAST(AreaId AS int) AS Id, LTRIM(RTRIM(ISNULL(Name, ''))) AS Name, LTRIM(RTRIM(ISNULL(PrinterName, ''))) AS PrinterName
FROM   dbo.Area
ORDER  BY AreaId;
SELECT ID AS Id, LTRIM(RTRIM(ISNULL(DepartmentName, ''))) AS Name, LTRIM(RTRIM(ISNULL(PrinterName, ''))) AS PrinterName
FROM   dbo.Department
ORDER  BY ID;";
        using var db = _connectionFactory.CreateConnection();
        using var results = await db.QueryMultipleAsync(sql);
        return new PrintTargets
        {
            Areas = (await results.ReadAsync<PrintTarget>()).ToList(),
            Kitchens = (await results.ReadAsync<PrintTarget>()).ToList()
        };
    }

    private sealed class PrintSession : IPrintSession
    {
        private readonly SqlConnection _db;

        public PrintSession(SqlConnection db)
        {
            _db = db;
        }

        public bool IsOpen => _db.State == ConnectionState.Open;

        public void Dispose() => _db.Dispose();

        // Runs every few seconds over the whole table, so it must not wait for an order being saved, nor hold it up: NOLOCK.
        // The lines themselves are read afterwards with normal locking, i.e. only once the order is saved.
        public async Task<List<PendingPrint>> GetPendingAsync()
        {
            const string sql = @"
SELECT OrderNo, ISNULL(Invoice, '') AS Invoice,
       CAST(MAX(CASE WHEN IsInvoicePrint = 'N' THEN 1 ELSE 0 END) AS bit) AS InvoicePending,
       CAST(MAX(CASE WHEN IsPrinted = 'N' THEN 1 ELSE 0 END) AS bit)      AS KotPending
FROM   dbo.Sale WITH (NOLOCK)
WHERE  (IsInvoicePrint = 'N' OR IsPrinted = 'N') AND OrderNo IS NOT NULL
GROUP  BY OrderNo, ISNULL(Invoice, '')
ORDER  BY MIN(SalesID)";
            return (await _db.QueryAsync<PendingPrint>(sql)).ToList();
        }

        // The legacy procedure, unchanged: each club has its own version of it.
        public async Task<List<InvoiceRow>> GetInvoiceAsync(PendingPrint order) =>
            (await _db.QueryAsync<InvoiceRow>("dbo.SP_ReportInvoice", new { InvoieNo = order.Invoice, order.OrderNo },
                commandType: CommandType.StoredProcedure)).ToList();

        // SP_ReportInvoiceKOT, read once for all kitchens instead of once per kitchen. Same columns and rules, except that
        // the procedure fails on an order with two open items (a subquery then returns two rows), which lost the whole KOT.
        public async Task<List<KotRow>> GetKotLinesAsync(PendingPrint order)
        {
            const string sql = @"
SELECT s.SalesID, s.Invoice, s.OrderNo, s.KOT, ss.SaleDT, s.CategoryId, s.Area, s.TblNo,
       s.ItemName, s.Instruction, s.Priority, s.Reprint, s.OptionsID, s.AddonsID,
       ISNULL(s.SQty, 0) AS SQty, ISNULL(s.rQty, 0) AS rQty, ISNULL(s.CPU, 0) AS CPU, ISNULL(s.RPU, 0) AS RPU,
       c.CusName, c.CardNo, c.MembershipNO, w.WaiterName, sc.ServiceName, kot.OrderFrom, kot.ServeDate, v.VoidReason,
       CASE WHEN ISNULL(s.OptionsID, '') <> '' THEN CAST(o.KitchenID AS nvarchar(30))
            WHEN s.Item_id = '9999' AND ISNULL(s.AddonsID, '') = '' THEN CAST(s.Department AS nvarchar(30))
            ELSE LTRIM(RTRIM(i.Department)) END AS KitchenId
FROM   dbo.Sale s
LEFT   JOIN dbo.Customer c       ON c.PrvCusID = s.PrvCusID
LEFT   JOIN dbo.WaiterSetup w    ON w.WaiterID = s.Waiter
LEFT   JOIN dbo.SSummary ss      ON ss.Invoice = s.Invoice
LEFT   JOIN dbo.ServiceCharge sc ON sc.ID = ss.ServiceChargeId
LEFT   JOIN dbo.Items i          ON i.Item_id = s.Item_id
LEFT   JOIN dbo.Options o        ON o.OptionsID = s.OptionsID
OUTER  APPLY (SELECT TOP 1 k.OrderFrom, k.ServeDate FROM dbo.KOTProcessing k WHERE k.KOT = ss.KOT) kot
OUTER  APPLY (SELECT TOP 1 x.VoidReason FROM dbo.SSummary x WHERE s.rQty > 0 AND x.cInvoice = s.Invoice ORDER BY x.SaleDT DESC) v
WHERE  s.Invoice = @Invoice AND s.OrderNo = @OrderNo AND s.IsPrinted = 'N'
ORDER  BY s.Item_id, s.ItemSL, s.OptionsID, s.AddonsID";
            return (await _db.QueryAsync<KotRow>(sql, new { order.Invoice, order.OrderNo })).ToList();
        }

        public Task MarkInvoicePrintedAsync(PendingPrint order) =>
            _db.ExecuteAsync("UPDATE dbo.Sale SET IsInvoicePrint = 'Y' WHERE Invoice = @Invoice AND OrderNo = @OrderNo",
                new { order.Invoice, order.OrderNo });

        public Task MarkKotPrintedAsync(IReadOnlyCollection<decimal> salesIds) =>
            _db.ExecuteAsync("UPDATE dbo.Sale SET IsPrinted = 'Y' WHERE SalesID IN @Ids", new { Ids = salesIds });
    }
}
