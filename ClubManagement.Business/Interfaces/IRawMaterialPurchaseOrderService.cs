using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

public interface IRawMaterialPurchaseOrderService
{
    Task<RawMaterialPurchaseOrderData> GetAsync(string userId);
    Task<Result> AddLineAsync(string userId, PurchaseOrderAddLineRequest request);
    Task<Result> RemoveLineAsync(string userId, int rawMaterialId);
    Task<Result> LoadApprovedRequisitionAsync(string userId, LoadApprovedRequisitionRequest request);
    Task<Result<string>> PostAsync(string userId, PostPurchaseOrderRequest request);
}
