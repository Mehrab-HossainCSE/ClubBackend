using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>Reads for the stock reports (Reports > Stock Report). Reads only; nothing is written.</summary>
public interface IStockReportRepository
{
    Task<StockReportLookups> GetLookupsAsync();

    /// <summary>Legacy FrmRawMaterialStockReport.LoadReport: sp_getStockReport / sp_getStockReportOnlyZero.</summary>
    Task<List<RawMaterialStockRow>> GetRawMaterialStockAsync(RawMaterialStockReportRequest request);

    /// <summary>Legacy FrmRawMaterialConsumtionController: GetRawMaterialConsumtion (dates already checked).</summary>
    Task<List<RawMaterialConsumptionRow>> GetRawMaterialConsumptionAsync(DateTime fromDate, DateTime toDate, int groupId, int rawMaterialId, int kitchenId);

    /// <summary>SP_GetItemWiseSaleReportNonInventory for all categories and items.</summary>
    Task<List<NonInventorySaleRow>> GetNonInventorySalesAsync(DateTime fromDate, DateTime toDate, int kitchenId);

    /// <summary>Legacy ReceiveReportRestuarantController: one of three procedures by request.Type (dates already checked).</summary>
    Task<RawMaterialReceiveReport> GetRawMaterialReceiveAsync(RawMaterialReceiveReportRequest request);

    /// <summary>Legacy DamageLostReportRestuarantController: SP_ReportRawMaterialDML (dates already checked).</summary>
    Task<List<DamageLostRow>> GetDamageLostAsync(DamageLostReportRequest request);

    /// <summary>Legacy SupplierReturnReportController: SP_ReportRawMaterialReturn (dates already checked).</summary>
    Task<List<SupplierReturnRow>> GetSupplierReturnsAsync(SupplierReturnReportRequest request);

    /// <summary>Legacy PeriodicalStockReportController: opening, movement and closing per raw material (dates already checked).</summary>
    Task<List<PeriodicalStockRow>> GetPeriodicalStockAsync(PeriodicalStockReportRequest request);

    Task<List<string>> GetKitchenIssueChallansAsync(DateTime fromDate, DateTime toDate, int kitchenId);

    /// <summary>Legacy sp_RawMaterialKitchenIssueRcv_rpt, called with its original filter order.</summary>
    Task<List<KitchenIssueReportRow>> GetKitchenIssueReportAsync(KitchenIssueReportRequest request);
}
