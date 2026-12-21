using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>Reports > Sales Report. Dates are whole days, both included, unless noted.</summary>
public interface ISalesReportRepository
{
    Task<SalesReportLookups> GetLookupsAsync();
    Task<SalesReportMemberLookups> GetMemberLookupsAsync();

    Task<List<SalesInvoiceRow>> GetSalesSummaryAsync(DateTime from, DateTime to);
    Task<List<SalesDetailRow>> GetSalesDetailsAsync(DateTime from, DateTime to, string categoryId, string itemId, int serviceTypeId);
    Task<List<WaiterSaleRow>> GetWaiterSalesAsync(DateTime from, DateTime to, string waiterId);

    Task<List<ItemSaleRow>> GetItemSalesAsync(DateTime from, DateTime to, string categoryId, string itemId, int kitchenId, int serviceTypeId);
    Task<List<ItemSaleRow>> GetItemSalesByCategoryAsync(DateTime from, DateTime to, string categoryId, string itemId, int kitchenId, int serviceTypeId);
    Task<List<ItemSaleRow>> GetNonInventorySalesAsync(DateTime from, DateTime to, string categoryId, string itemId, int kitchenId, int serviceTypeId);
    Task<List<ItemSaleRow>> GetComplementarySalesAsync(DateTime from, DateTime to, string categoryId);

    Task<List<CategorySaleRow>> GetCategorySalesAsync(DateTime from, DateTime to, string categoryId, string itemId);
    Task<List<MonthSaleRow>> GetMonthSalesAsync(DateTime from, DateTime to, string categoryId, string itemId);

    /// <summary>The ten best (or worst) selling items.</summary>
    Task<List<SellerRow>> GetSellersAsync(bool best, DateTime from, DateTime to, string categoryId, string itemId);

    /// <summary>From and to carry a time.</summary>
    Task<List<HourSaleRow>> GetHourSalesAsync(DateTime from, DateTime to, string categoryId, string itemId);

    Task<List<SalesInvoiceRow>> GetMemberSalesSummaryAsync(DateTime from, DateTime to, string memberId, string cardNo, int memberTypeId, int serviceTypeId, int activeStatusId);
    Task<List<MemberSaleLine>> GetMemberSaleLinesAsync(DateTime from, DateTime to, string categoryId, string itemId, string memberId, string cardNo, int memberTypeId, int serviceTypeId, int activeStatusId);

    Task<List<AreaSaleRow>> GetAreaSalesAsync(DateTime from, DateTime to, string categoryId, string itemId, string area);
    Task<List<SalesVoidRow>> GetSalesVoidsAsync(DateTime from, DateTime to, string categoryId, string itemId);
    Task<List<ProductionSaleRow>> GetProductionVsSaleAsync(DateTime from, DateTime to);
    Task<List<PaidUnpaidRow>> GetPaidUnpaidAsync(DateTime from, DateTime to, string status);
}
