using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

public interface IStockReconciliationRepository
{
    Task<StockReconciliationData> GetDataAsync();
    Task<List<StockReconciliationLotDto>> GetLotsAsync(int shopId, int? groupId, int? rawMaterialId);
    Task<string?> SaveAsync(string userId, SaveStockReconciliationRequest request);
    Task<List<StockReconciliationHistoryDto>> GetHistoryAsync(DateTime fromDate, DateTime toDate);
    Task<List<StockReconciliationLotDto>> GetReportAsync(string reconciliationNo);
}
