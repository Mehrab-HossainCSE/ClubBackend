using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

public interface IRawMaterialPurchaseOrderRepository
{
    Task<RawMaterialPurchaseOrderData> GetAsync(string userId);
    Task<bool> AddLineAsync(string userId, PurchaseOrderAddLineRequest request);
    Task<bool> RemoveLineAsync(string userId, int rawMaterialId);
    Task<bool> LoadApprovedRequisitionAsync(string userId, LoadApprovedRequisitionRequest request);
    Task<string?> PostAsync(string userId, PostPurchaseOrderRequest request);
}
