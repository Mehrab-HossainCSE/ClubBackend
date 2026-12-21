using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

public class RawMaterialPurchaseOrderService : IRawMaterialPurchaseOrderService
{
    private readonly IRawMaterialPurchaseOrderRepository _repository;
    public RawMaterialPurchaseOrderService(IRawMaterialPurchaseOrderRepository repository) => _repository = repository;
    public Task<RawMaterialPurchaseOrderData> GetAsync(string userId) => _repository.GetAsync(userId);
    public async Task<Result> AddLineAsync(string userId, PurchaseOrderAddLineRequest request)
    {
        if (request.SupplierId <= 0) return Result.Fail("Select supplier");
        if (request.RawMaterialId <= 0) return Result.Fail("Select Raw material");
        if (request.AppCost <= 0) return Result.Fail("Enter Price");
        if (request.OrderQty <= 0) return Result.Fail("Enter Quantity");
        if (request.AppCost > 10_000_000 || request.OrderQty > 10_000_000) return Result.Fail("Price and quantity must be 10,000,000 or less.");
        if (decimal.Round(request.AppCost, 4) != request.AppCost || decimal.Round(request.OrderQty, 4) != request.OrderQty) return Result.Fail("Price and quantity can have at most 4 decimal places.");
        return await _repository.AddLineAsync(userId, request) ? Result.Success("Added") : Result.Fail("Could not add the purchase order line.");
    }
    public async Task<Result> RemoveLineAsync(string userId, int rawMaterialId) =>
        rawMaterialId > 0 && await _repository.RemoveLineAsync(userId, rawMaterialId) ? Result.Success("Removed") : Result.Fail("Purchase order line was not found.");
    public async Task<Result> LoadApprovedRequisitionAsync(string userId, LoadApprovedRequisitionRequest request)
    {
        if (request.SupplierId <= 0 || string.IsNullOrWhiteSpace(request.RequisitionNo)) return Result.Fail("Select an approved requisition.");
        return await _repository.LoadApprovedRequisitionAsync(userId, request) ? Result.Success("Approved requisition loaded") : Result.Fail("The requisition is not approved for this supplier, or the current draft must be cleared first.");
    }
    public async Task<Result<string>> PostAsync(string userId, PostPurchaseOrderRequest request)
    {
        if (request.SupplierId <= 0) return Result<string>.Fail("Select Supplier");
        if (request.PoDate.Date > DateTime.Today || request.DeliveryDate.Date < request.PoDate.Date) return Result<string>.Fail("Enter valid purchase and delivery dates.");
        var poNo = await _repository.PostAsync(userId, request);
        return poNo is null ? Result<string>.Fail("No data for save, or the supplier does not match the current purchase order.") : SetupRules.Saved(poNo, "Challan Posted Successfully");
    }
}
