using System.Data;
using System.Globalization;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Reports > Sales Report. Calls the same stored procedures as the WinForms reports. Two are replaced by a query that
/// returns the same rows, because the procedures look up every line one by one: Sales Details and Sales Void.
/// Reads only.
/// </summary>
public class SalesReportRepository : ISalesReportRepository
{
    private const int TimeoutSeconds = 300;

    private readonly IDbConnectionFactory _connectionFactory;

    public SalesReportRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // Legacy: CLHelper.LoadCategory / LoadItem (active and inactive items) / LoadArea, DepartmentRepository,
    // ServiceChargeRepositories, and the waiter list of FrmWaiterWiseSalesSummaryReport.
    public async Task<SalesReportLookups> GetLookupsAsync()
    {
        const string sql = @"
SELECT RTRIM(Category_Id) AS Id, ISNULL(Category_Name, '') AS Name FROM dbo.Category ORDER BY Category_Name;
SELECT RTRIM(Item_id) AS Id, ISNULL(Item_name, '') AS Name, RTRIM(ISNULL(Item_CategoryId, '')) AS CategoryId FROM dbo.Items ORDER BY Item_name;
SELECT ID AS Id, ISNULL(DepartmentName, '') AS Name FROM dbo.Department ORDER BY DepartmentName;
SELECT ID AS Id, ISNULL(ServiceName, '') AS Name FROM dbo.ServiceCharge ORDER BY ID;
SELECT DISTINCT RTRIM(WaiterID) AS Id, ISNULL(WaiterName, '') AS Name FROM dbo.WaiterSetup ORDER BY Name;
SELECT DISTINCT Name FROM dbo.Area WHERE ISNULL(Name, '') <> '' ORDER BY Name;";
        using var db = _connectionFactory.CreateConnection();
        using var grid = await db.QueryMultipleAsync(sql);
        return new SalesReportLookups
        {
            Categories = (await grid.ReadAsync<SalesReportOption>()).ToList(),
            Items = (await grid.ReadAsync<SalesReportItemOption>()).ToList(),
            Kitchens = (await grid.ReadAsync<ReportOption>()).ToList(),
            ServiceTypes = (await grid.ReadAsync<ReportOption>()).ToList(),
            Waiters = (await grid.ReadAsync<SalesReportOption>()).ToList(),
            Areas = (await grid.ReadAsync<string>()).ToList()
        };
    }

    // Legacy frmMemberSalesReport.LoadMember: every member, narrowed by member category and active status.
    public async Task<SalesReportMemberLookups> GetMemberLookupsAsync()
    {
        const string sql = @"
SELECT RTRIM(PrvCusID) AS PrvCusId, LTRIM(RTRIM(ISNULL(CusName, ''))) AS CusName, ISNULL(MembershipNO, '') AS MembershipNo,
       ISNULL(CardNo, '') AS CardNo, ISNULL(MemberTypeId, 0) AS MemberTypeId, ISNULL(MemberActiveStatusId, 0) AS ActiveStatusId
FROM dbo.Customer
WHERE ISNULL(PrvCusID, '') <> ''
ORDER BY CusName;
SELECT Id, Name FROM dbo.mem_MemberType ORDER BY Name;
SELECT Id, Name FROM dbo.mem_MemberActiveStatus ORDER BY Name;";
        using var db = _connectionFactory.CreateConnection();
        using var grid = await db.QueryMultipleAsync(sql);
        return new SalesReportMemberLookups
        {
            Members = (await grid.ReadAsync<SalesReportMemberOption>()).ToList(),
            MemberTypes = (await grid.ReadAsync<ReportOption>()).ToList(),
            ActiveStatuses = (await grid.ReadAsync<ReportOption>()).ToList()
        };
    }

    public Task<List<SalesInvoiceRow>> GetSalesSummaryAsync(DateTime from, DateTime to) =>
        ProcAsync<SalesInvoiceRow>("dbo.SP_GetSaleSummaryReport", new { StartDate = from.Date, EndDate = to.Date });

    // SP_GetSalesDetailsReportUrbanSpice (8.6 s for one month on live) runs sub-queries over all of Sale and SSummary for
    // each line. Same rows here. It also takes a category and an item but never uses them; here they do filter.
    public Task<List<SalesDetailRow>> GetSalesDetailsAsync(DateTime from, DateTime to, string categoryId, string itemId, int serviceTypeId)
    {
        const string sql = @"
SELECT 'Sales' AS GroupName, s.Invoice, ss.SaleDT, s.ItemName, s.RPU + s.DiscAmtPrd AS RPU, s.SQty,
       s.VAT AS VatAmt, s.DiscAmtPrd * s.SQty AS DiscAmt, s.ServiceCharge AS SrvChrg, s.SalesID AS SortId
FROM dbo.Sale s
INNER JOIN dbo.SSummary ss ON ss.Invoice = s.Invoice
WHERE s.SaleDT BETWEEN @From AND @To
  AND (ss.ServiceChargeId = @ServiceTypeId OR @ServiceTypeId = -1)
  AND (s.CategoryId = @CategoryId OR @CategoryId = 'ALL')
  AND (s.Item_id = @ItemId OR @ItemId = 'ALL')
UNION ALL
SELECT 'Sales Cancel', c.Invoice, ss.SaleDT, s.ItemName, s.RPU + s.DiscAmtPrd, -s.rQty,
       -s.VAT, s.DiscAmtPrd * s.rQty, -s.ServiceCharge, s.SalesID
FROM dbo.Sale s
INNER JOIN dbo.SSummary ss ON ss.Invoice = s.Invoice
LEFT JOIN (SELECT cInvoice, MIN(Invoice) AS Invoice FROM dbo.SSummary WHERE cInvoice <> '' GROUP BY cInvoice) c ON c.cInvoice = s.Invoice
WHERE s.SaleDT BETWEEN @From AND @To
  AND s.rQty > 0
  AND (ss.ServiceChargeId = @ServiceTypeId OR @ServiceTypeId = -1)
  AND (s.CategoryId = @CategoryId OR @CategoryId = 'ALL')
  AND (s.Item_id = @ItemId OR @ItemId = 'ALL')
ORDER BY GroupName, SortId
OPTION (RECOMPILE);";
        var parameters = Filter(from, to, categoryId, itemId);
        parameters.Add("@ServiceTypeId", serviceTypeId, DbType.Int32);
        return QueryAsync<SalesDetailRow>(sql, parameters);
    }

    public Task<List<WaiterSaleRow>> GetWaiterSalesAsync(DateTime from, DateTime to, string waiterId) =>
        ProcAsync<WaiterSaleRow>("dbo.SP_GetCashierWiseSaleSummaryReport", new { UserId = waiterId, StartDate = from.Date, EndDate = to.Date });

    public Task<List<ItemSaleRow>> GetItemSalesAsync(DateTime from, DateTime to, string categoryId, string itemId, int kitchenId, int serviceTypeId) =>
        ItemProcAsync("dbo.SP_GetItemWiseSaleReport", from, to, categoryId, itemId, kitchenId, serviceTypeId);

    public Task<List<ItemSaleRow>> GetItemSalesByCategoryAsync(DateTime from, DateTime to, string categoryId, string itemId, int kitchenId, int serviceTypeId) =>
        ItemProcAsync("dbo.SP_GetItemWiseSaleReport2", from, to, categoryId, itemId, kitchenId, serviceTypeId);

    public Task<List<ItemSaleRow>> GetNonInventorySalesAsync(DateTime from, DateTime to, string categoryId, string itemId, int kitchenId, int serviceTypeId) =>
        ItemProcAsync("dbo.SP_GetItemWiseSaleReportNonInventory", from, to, categoryId, itemId, kitchenId, serviceTypeId);

    public Task<List<ItemSaleRow>> GetComplementarySalesAsync(DateTime from, DateTime to, string categoryId) =>
        ProcAsync<ItemSaleRow>("dbo.SP_GetItemWiseSaleReportComplemn",
            new { StartDate = from.Date, EndDate = to.Date, Category = categoryId, Product = SalesReportRequest.All });

    public Task<List<CategorySaleRow>> GetCategorySalesAsync(DateTime from, DateTime to, string categoryId, string itemId) =>
        ProcAsync<CategorySaleRow>("dbo.SP_GetCategoryWiseSaleReport", new { SDate = from.Date, EDate = to.Date, Category = categoryId, Product = itemId });

    public Task<List<MonthSaleRow>> GetMonthSalesAsync(DateTime from, DateTime to, string categoryId, string itemId) =>
        ProcAsync<MonthSaleRow>("dbo.SP_GetMonthWiseSaleReport", new { SDate = from.Date, EDate = to.Date, Category = categoryId, Product = itemId });

    public Task<List<SellerRow>> GetSellersAsync(bool best, DateTime from, DateTime to, string categoryId, string itemId) =>
        ProcAsync<SellerRow>(best ? "dbo.SP_GetTopSellerItems" : "dbo.SP_GetWorstSellerItems",
            new { SDate = from.Date, EDate = to.Date, Category = categoryId, Product = itemId });

    public Task<List<HourSaleRow>> GetHourSalesAsync(DateTime from, DateTime to, string categoryId, string itemId) =>
        ProcAsync<HourSaleRow>("dbo.SP_GetTimeWiseSaleReport", new { SDate = from, EDate = to, Category = categoryId, Product = itemId });

    public Task<List<SalesInvoiceRow>> GetMemberSalesSummaryAsync(DateTime from, DateTime to, string memberId, string cardNo, int memberTypeId, int serviceTypeId, int activeStatusId) =>
        ProcAsync<SalesInvoiceRow>("dbo.SP_GetCustomerSaleSummaryReport", new
        {
            StartDate = from.Date, EndDate = to.Date, CustomerID = memberId, CardID = cardNo,
            MemberTypeId = memberTypeId, ServiceType = serviceTypeId, ActiveStatus = activeStatusId
        });

    public Task<List<MemberSaleLine>> GetMemberSaleLinesAsync(DateTime from, DateTime to, string categoryId, string itemId, string memberId, string cardNo, int memberTypeId, int serviceTypeId, int activeStatusId) =>
        ProcAsync<MemberSaleLine>("dbo.SP_GetMemberSaleDetailsReport", new
        {
            StartDate = from.Date, EndDate = to.Date, Category = categoryId, Product = itemId, IsOptions = "N", CustomerId = memberId,
            CardID = cardNo, MemberTypeId = memberTypeId, ServiceType = serviceTypeId, ActiveStatus = activeStatusId
        });

    public Task<List<AreaSaleRow>> GetAreaSalesAsync(DateTime from, DateTime to, string categoryId, string itemId, string area) =>
        ProcAsync<AreaSaleRow>("dbo.SP_GetAreaSaleReport",
            new { StartDate = from.Date, EndDate = to.Date, Category = categoryId, Product = itemId, IsOptions = "N", AreaName = area });

    // SP_ReportSalesVoid (19 s for one month on live) searches SSummary by cInvoice, which has no index, five times per line.
    // Same rows here. The period is the day the item was sold, not the day it was voided, as legacy.
    public Task<List<SalesVoidRow>> GetSalesVoidsAsync(DateTime from, DateTime to, string categoryId, string itemId)
    {
        const string sql = @"
WITH voids AS (
    SELECT cInvoice, Invoice, SaleDT, VoidReason, ROW_NUMBER() OVER (PARTITION BY cInvoice ORDER BY Invoice) AS Nr
    FROM dbo.SSummary
    WHERE cInvoice <> ''
)
SELECT s.SaleDT, CAST(v.SaleDT AS date) AS VoidDate, s.ItemName,
       (SELECT TOP 1 c.MembershipNO FROM dbo.Customer c WHERE c.PrvCusID = s.PrvCusID) AS MembershipId,
       v.Invoice, v.VoidReason, s.RPU + s.DiscAmtPrd AS RPU, s.rQty AS SQty, s.VAT AS VatAmt,
       s.DiscAmtPrd * s.rQty AS DiscAmt, s.ServiceCharge AS SrvChrg
FROM dbo.Sale s
LEFT JOIN voids v ON v.cInvoice = s.Invoice AND v.Nr = 1
WHERE s.SaleDT BETWEEN @From AND @To
  AND s.rQty > 0
  AND (s.CategoryId = @CategoryId OR @CategoryId = 'ALL')
  AND (s.Item_id = @ItemId OR @ItemId = 'ALL')
ORDER BY VoidDate, v.Invoice, s.SalesID
OPTION (RECOMPILE);";
        return QueryAsync<SalesVoidRow>(sql, Filter(from, to, categoryId, itemId));
    }

    // The procedure takes its dates as text (NVARCHAR(12)); yyyyMMdd reads the same under every date format.
    public Task<List<ProductionSaleRow>> GetProductionVsSaleAsync(DateTime from, DateTime to) =>
        ProcAsync<ProductionSaleRow>("dbo.sp_getProductionvsSaleReport", new
        {
            FromDate = from.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
            ToDate = to.ToString("yyyyMMdd", CultureInfo.InvariantCulture)
        });

    // Legacy SaleRepositories.GetPaidUnpaidInvoiceReportData.
    public Task<List<PaidUnpaidRow>> GetPaidUnpaidAsync(DateTime from, DateTime to, string status)
    {
        const string sql = @"
SELECT ss.Invoice, ss.SaleDT, ss.TotalAmt, ss.VAT, ss.ServiceCharge, ss.NetAmt, c.CusName, c.MembershipNo, c.CardNo,
       CASE WHEN ss.isMemberPaid = 0 THEN 'Unpaid' ELSE 'Paid' END AS MemberPayStatus
FROM dbo.SSummary ss
INNER JOIN dbo.Customer c ON c.PrvCusID = ss.PrvCusID
WHERE ss.SaleDT >= @From AND ss.SaleDT < DATEADD(day, 1, @To)
  AND LEFT(ss.Invoice, 2) <> 'CR'
  AND (@Status = 'ALL' OR (@Status = 'PAID' AND ss.isMemberPaid = 1) OR (@Status = 'UNPAID' AND ss.isMemberPaid = 0))
ORDER BY ss.SaleDT, ss.Invoice
OPTION (RECOMPILE);";
        var parameters = new DynamicParameters();
        parameters.Add("@From", from.Date, DbType.Date);
        parameters.Add("@To", to.Date, DbType.Date);
        parameters.Add("@Status", status, DbType.AnsiString, size: 10);
        return QueryAsync<PaidUnpaidRow>(sql, parameters);
    }

    private Task<List<ItemSaleRow>> ItemProcAsync(string procedure, DateTime from, DateTime to, string categoryId, string itemId, int kitchenId, int serviceTypeId) =>
        ProcAsync<ItemSaleRow>(procedure, new
        {
            StartDate = from.Date, EndDate = to.Date, Category = categoryId, Product = itemId,
            Department = kitchenId.ToString(CultureInfo.InvariantCulture), ServiceType = serviceTypeId
        });

    private static DynamicParameters Filter(DateTime from, DateTime to, string categoryId, string itemId)
    {
        var parameters = new DynamicParameters();
        parameters.Add("@From", from.Date, DbType.Date);
        parameters.Add("@To", to.Date, DbType.Date);
        parameters.Add("@CategoryId", categoryId, DbType.String, size: 50);
        parameters.Add("@ItemId", itemId, DbType.String, size: 50);
        return parameters;
    }

    private async Task<List<T>> ProcAsync<T>(string procedure, object parameters)
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<T>(procedure, parameters, commandType: CommandType.StoredProcedure, commandTimeout: TimeoutSeconds)).AsList();
    }

    private async Task<List<T>> QueryAsync<T>(string sql, DynamicParameters parameters)
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<T>(sql, parameters, commandTimeout: TimeoutSeconds)).AsList();
    }
}
