using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

public interface IStockReconciliationService
{
    Task<StockReconciliationData> GetDataAsync();
    Task<List<StockReconciliationLotDto>> GetLotsAsync(int shopId, int? groupId, int? rawMaterialId);
    Task<Result<StockReconciliationResultDto>> SaveAsync(string userId, SaveStockReconciliationRequest request);
    Task<List<StockReconciliationHistoryDto>> GetHistoryAsync(DateTime fromDate, DateTime toDate);
    Task<List<StockReconciliationLotDto>> GetReportAsync(string reconciliationNo);
}
