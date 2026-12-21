using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;
namespace ClubManagement.Business.Services;
public sealed class RawMaterialStockOperationService : IRawMaterialStockOperationService
{
    private readonly IRawMaterialStockOperationRepository _repository;
    public RawMaterialStockOperationService(IRawMaterialStockOperationRepository repository) => _repository = repository;
    public Task<ReceivingData> GetReceivingAsync() => _repository.GetReceivingAsync();
    public Task<List<UnreceivedPurchaseOrderLineDto>> GetPurchaseOrderLinesAsync(string poNo) => _repository.GetPurchaseOrderLinesAsync(poNo);
    public async Task<Result<string>> ReceiveAsync(string userId, ReceivePurchaseOrderRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.PoNo) || request.Lines.Count == 0) return Result<string>.Fail("Select a purchase order and enter received quantities.");
        if (request.Lines.Select(l => l.RawMaterialId).Distinct().Count() != request.Lines.Count) return Result<string>.Fail("Each raw material can appear only once in the receipt.");
        if (request.Lines.Any(l => l.Qty <= 0 || l.BonusQty < 0 || l.Cpu <= 0 || l.Qty > 10_000_000 || l.BonusQty > 10_000_000 || decimal.Round(l.Qty,4)!=l.Qty || decimal.Round(l.BonusQty,4)!=l.BonusQty || decimal.Round(l.Cpu,4)!=l.Cpu)) return Result<string>.Fail("Enter valid quantities and cost (up to 4 decimal places).");
        var challan = await _repository.ReceiveAsync(userId, request);
        return challan is null ? Result<string>.Fail("The receipt exceeds the remaining purchase order quantity or the order is no longer open.") : SetupRules.Saved(challan, "Receiving challan posted successfully");
    }
    public Task<StockOperationData> GetStockOperationDataAsync() => _repository.GetStockOperationDataAsync();
    public async Task<Result<string>> PostStockOperationAsync(string userId, StockOperationRequest request, bool damage)
    {
        if (request.SupplierId <= 0 || request.Lines.Count == 0) return Result<string>.Fail("Select supplier and at least one stock lot.");
        if (request.OperationDate.Date > DateTime.Today) return Result<string>.Fail("Operation date cannot be in the future.");
        if (request.Lines.Any(l => l.Qty <= 0 || l.Qty > 10_000_000 || decimal.Round(l.Qty,4)!=l.Qty)) return Result<string>.Fail("Enter valid quantities with up to 4 decimal places.");
        var challan = await _repository.PostStockOperationAsync(userId, request, damage);
        return challan is null ? Result<string>.Fail("The selected quantity is greater than available stock.") : SetupRules.Saved(challan, damage ? "Damage and lost challan posted successfully" : "Return challan posted successfully");
    }
    public Task<ChallanReturnData> GetChallanReturnsAsync(int? supplierId) => _repository.GetChallanReturnsAsync(supplierId);
    public async Task<Result<string>> PostChallanReturnAsync(string userId, PostChallanReturnRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ChallanNo)) return Result<string>.Fail("Select a receiving challan.");
        var challan = await _repository.PostChallanReturnAsync(userId, request);
        return challan is null ? Result<string>.Fail("The receiving challan was already returned or its stock is no longer available.") : SetupRules.Saved(challan, "Return challan posted successfully");
    }

    public Task<KitchenOperationData> GetKitchenIssueDataAsync() => _repository.GetKitchenIssueDataAsync();
    public async Task<Result<string>> PostKitchenIssueAsync(string userId, PostKitchenIssueRequest request)
    {
        if (request.KitchenId <= 0 || request.Lines.Count == 0)
            return Result<string>.Fail("Select a kitchen and at least one raw material.");
        if (request.IssueDate.Date > DateTime.Today)
            return Result<string>.Fail("Issue date cannot be in the future.");
        if (request.Lines.Any(l => l.Qty <= 0 || l.Qty > 10_000_000 || decimal.Round(l.Qty, 4) != l.Qty))
            return Result<string>.Fail("Enter valid quantities with up to 4 decimal places.");
        var challan = await _repository.PostKitchenIssueAsync(userId, request);
        return challan is null
            ? Result<string>.Fail("Selected stock is not available.")
            : SetupRules.Saved(challan, "Kitchen issue challan posted successfully");
    }
    public Task<List<PendingKitchenIssueDto>> GetPendingKitchenIssuesAsync() => _repository.GetPendingKitchenIssuesAsync();
    public Task<List<PendingKitchenIssueLineDto>> GetPendingKitchenIssueLinesAsync(string challanNo) =>
        _repository.GetPendingKitchenIssueLinesAsync(challanNo);
    public async Task<Result<string>> ReceiveKitchenChallanAsync(string userId, ReceiveKitchenChallanRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ChallanNo) || request.Lines.Count == 0)
            return Result<string>.Fail("Select a pending kitchen challan.");
        if (request.ReceivedDate.Date > DateTime.Today)
            return Result<string>.Fail("Received date cannot be in the future.");
        if (request.Lines.Any(l => l.Id <= 0 || l.ReceivedQty < 0 || l.ReceivedQty > 10_000_000))
            return Result<string>.Fail("Enter valid received quantities.");
        var challan = await _repository.ReceiveKitchenChallanAsync(userId, request);
        return challan is null
            ? Result<string>.Fail("The challan is no longer pending or received quantity is invalid.")
            : SetupRules.Saved(challan, "Kitchen challan received successfully");
    }
    public Task<KitchenOperationData> GetKitchenReturnDataAsync() => _repository.GetKitchenReturnDataAsync();
    public async Task<Result<string>> PostKitchenReturnAsync(string userId, PostKitchenReturnRequest request)
    {
        if (request.KitchenId <= 0 || request.Lines.Count == 0)
            return Result<string>.Fail("Select a kitchen and at least one raw material.");
        if (request.ReturnDate.Date > DateTime.Today)
            return Result<string>.Fail("Return date cannot be in the future.");
        if (request.Lines.Any(l => l.Qty <= 0 || l.Qty > 10_000_000 || decimal.Round(l.Qty, 4) != l.Qty))
            return Result<string>.Fail("Enter valid quantities with up to 4 decimal places.");
        var challan = await _repository.PostKitchenReturnAsync(userId, request);
        return challan is null
            ? Result<string>.Fail("Selected kitchen stock is not available.")
            : SetupRules.Saved(challan, "Kitchen return challan posted successfully");
    }
}
