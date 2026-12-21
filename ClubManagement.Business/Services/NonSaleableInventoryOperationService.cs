using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

public sealed class NonSaleableInventoryOperationService : INonSaleableInventoryOperationService
{
    private readonly INonSaleableInventoryOperationRepository _repository;
    public NonSaleableInventoryOperationService(INonSaleableInventoryOperationRepository repository) => _repository = repository;
    public Task<NonSaleableInventoryOperationData> GetDataAsync() => _repository.GetDataAsync();
    public Task<List<NonSaleableInventoryHistoryDto>> GetHistoryAsync(DateTime fromDate, DateTime toDate, bool damage) => _repository.GetHistoryAsync(fromDate.Date, toDate.Date, damage);

    public async Task<Result<NonSaleableInventoryOperationResultDto>> PostAsync(string userId, NonSaleableInventoryOperationRequest request, bool damage)
    {
        if (request.Lines.Count == 0 || request.Lines.Any(x => x.ItemId <= 0 || x.Quantity <= 0 || x.Quantity > 10_000_000 || decimal.Round(x.Quantity, 4) != x.Quantity || x.CostValue <= 0 || x.CostValue > 10_000_000 || decimal.Round(x.CostValue, 4) != x.CostValue))
            return Result<NonSaleableInventoryOperationResultDto>.Fail("Choose an item and enter a valid quantity and cost.");
        if (request.Lines.GroupBy(x => x.ItemId).Any(g => g.Count() > 1))
            return Result<NonSaleableInventoryOperationResultDto>.Fail("Each inventory item can only appear once in the draft.");
        var challanNo = await _repository.PostAsync(userId, request, damage);
        return challanNo is null
            ? Result<NonSaleableInventoryOperationResultDto>.Fail("Inventory item was not found. Refresh the list and try again.")
            : SetupRules.Saved(new NonSaleableInventoryOperationResultDto { ChallanNo = challanNo }, damage ? "Challan Posted Successfully" : "Challan Posted Successfully");
    }
}
