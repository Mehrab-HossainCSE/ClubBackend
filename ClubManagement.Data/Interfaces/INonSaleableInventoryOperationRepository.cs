using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

public interface INonSaleableInventoryOperationRepository
{
    Task<NonSaleableInventoryOperationData> GetDataAsync();
    Task<string?> PostAsync(string userId, NonSaleableInventoryOperationRequest request, bool damage);
    Task<List<NonSaleableInventoryHistoryDto>> GetHistoryAsync(DateTime fromDate, DateTime toDate, bool damage);
}
