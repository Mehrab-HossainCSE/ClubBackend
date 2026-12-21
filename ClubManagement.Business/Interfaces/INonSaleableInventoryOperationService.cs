using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

public interface INonSaleableInventoryOperationService
{
    Task<NonSaleableInventoryOperationData> GetDataAsync();
    Task<Result<NonSaleableInventoryOperationResultDto>> PostAsync(string userId, NonSaleableInventoryOperationRequest request, bool damage);
    Task<List<NonSaleableInventoryHistoryDto>> GetHistoryAsync(DateTime fromDate, DateTime toDate, bool damage);
}
