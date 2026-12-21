using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;
namespace ClubManagement.Business.Services;
public sealed class PreparationItemService : IPreparationItemService
{
    private readonly IPreparationItemRepository _repository;
    public PreparationItemService(IPreparationItemRepository repository) => _repository = repository;
    public Task<PreparationItemOperationData> GetProductionDataAsync() => _repository.GetProductionDataAsync();
    public async Task<Result<PreparationItemProductionPreview>> GetProductionPreviewAsync(int itemId, decimal batchQty)
    {
        if (itemId <= 0 || batchQty <= 0 || batchQty > 10_000_000 || decimal.Round(batchQty, 4) != batchQty) return Result<PreparationItemProductionPreview>.Fail("Choose a preparation item and enter a valid batch quantity.");
        var preview = await _repository.GetProductionPreviewAsync(itemId, batchQty);
        if (preview is null || preview.Lines.Count == 0) return Result<PreparationItemProductionPreview>.Fail("Preparation item recipe not found.");
        var shortage = preview.Lines.FirstOrDefault(x => !x.IsNonInventory && x.RequiredQty > x.BalanceQty);
        if (shortage is not null) return Result<PreparationItemProductionPreview>.Fail($"Stock is unavailable for {shortage.ElementName}. Required: {shortage.RequiredQty:0.####}; available: {shortage.BalanceQty:0.####}.");
        return Result<PreparationItemProductionPreview>.Success(preview);
    }
    public async Task<Result<PreparationItemProductionResultDto>> SaveProductionAsync(string userId, SavePreparationItemProductionRequest request)
    {
        if (request.ItemId <= 0 || request.BatchQty <= 0 || request.BatchQty > 10_000_000 || decimal.Round(request.BatchQty,4) != request.BatchQty) return Result<PreparationItemProductionResultDto>.Fail("Choose a preparation item and enter a valid batch quantity.");
        if (request.ExpiryDate.Date < DateTime.Today) return Result<PreparationItemProductionResultDto>.Fail("Expiry date cannot be in the past.");
        var batchNo = await _repository.SaveProductionAsync(userId, request);
        return batchNo is null ? Result<PreparationItemProductionResultDto>.Fail("Recipe stock changed or is unavailable. Refresh the recipe and try again.") : SetupRules.Saved(new PreparationItemProductionResultDto { BatchNo = batchNo }, "Saved Successfully");
    }
    public Task<PreparationItemDonationData> GetDonationDataAsync() => _repository.GetDonationDataAsync();
    public async Task<Result> DonateAsync(string userId, PreparationItemDonationBatchRequest request)
    {
        if (request.Donations.Count == 0 || request.Donations.Any(x => string.IsNullOrWhiteSpace(x.ItemId) || x.ItemQty <= 0 || x.ItemQty > 10_000_000 || decimal.Round(x.ItemQty,4) != x.ItemQty)) return Result.Fail("Choose preparation items and enter valid donation quantities.");
        return await _repository.DonateAsync(userId, request) ? Result.Success("Donation Succesfull") : Result.Fail("Item stock is unavailable. Refresh the batch list and try again.");
    }
}
