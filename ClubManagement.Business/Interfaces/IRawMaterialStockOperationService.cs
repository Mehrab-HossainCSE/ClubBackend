using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;
namespace ClubManagement.Business.Interfaces;
public interface IRawMaterialStockOperationService
{
    Task<ReceivingData> GetReceivingAsync();
    Task<List<UnreceivedPurchaseOrderLineDto>> GetPurchaseOrderLinesAsync(string poNo);
    Task<Result<string>> ReceiveAsync(string userId, ReceivePurchaseOrderRequest request);
    Task<StockOperationData> GetStockOperationDataAsync();
    Task<Result<string>> PostStockOperationAsync(string userId, StockOperationRequest request, bool damage);
    Task<ChallanReturnData> GetChallanReturnsAsync(int? supplierId);
    Task<Result<string>> PostChallanReturnAsync(string userId, PostChallanReturnRequest request);
    Task<KitchenOperationData> GetKitchenIssueDataAsync();
    Task<Result<string>> PostKitchenIssueAsync(string userId, PostKitchenIssueRequest request);
    Task<List<PendingKitchenIssueDto>> GetPendingKitchenIssuesAsync();
    Task<List<PendingKitchenIssueLineDto>> GetPendingKitchenIssueLinesAsync(string challanNo);
    Task<Result<string>> ReceiveKitchenChallanAsync(string userId, ReceiveKitchenChallanRequest request);
    Task<KitchenOperationData> GetKitchenReturnDataAsync();
    Task<Result<string>> PostKitchenReturnAsync(string userId, PostKitchenReturnRequest request);
}
