using ClubManagement.Models.BackOffice;
namespace ClubManagement.Data.Interfaces;
public interface IRawMaterialStockOperationRepository
{
    Task<ReceivingData> GetReceivingAsync();
    Task<List<UnreceivedPurchaseOrderLineDto>> GetPurchaseOrderLinesAsync(string poNo);
    Task<string?> ReceiveAsync(string userId, ReceivePurchaseOrderRequest request);
    Task<StockOperationData> GetStockOperationDataAsync();
    Task<string?> PostStockOperationAsync(string userId, StockOperationRequest request, bool damage);
    Task<ChallanReturnData> GetChallanReturnsAsync(int? supplierId);
    Task<string?> PostChallanReturnAsync(string userId, PostChallanReturnRequest request);
    Task<KitchenOperationData> GetKitchenIssueDataAsync();
    Task<string?> PostKitchenIssueAsync(string userId, PostKitchenIssueRequest request);
    Task<List<PendingKitchenIssueDto>> GetPendingKitchenIssuesAsync();
    Task<List<PendingKitchenIssueLineDto>> GetPendingKitchenIssueLinesAsync(string challanNo);
    Task<string?> ReceiveKitchenChallanAsync(string userId, ReceiveKitchenChallanRequest request);
    Task<KitchenOperationData> GetKitchenReturnDataAsync();
    Task<string?> PostKitchenReturnAsync(string userId, PostKitchenReturnRequest request);
}
