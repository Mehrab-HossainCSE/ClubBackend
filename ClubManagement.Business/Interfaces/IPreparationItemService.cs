using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;
namespace ClubManagement.Business.Interfaces;
public interface IPreparationItemService
{
    Task<PreparationItemOperationData> GetProductionDataAsync();
    Task<Result<PreparationItemProductionPreview>> GetProductionPreviewAsync(int itemId, decimal batchQty);
    Task<Result<PreparationItemProductionResultDto>> SaveProductionAsync(string userId, SavePreparationItemProductionRequest request);
    Task<PreparationItemDonationData> GetDonationDataAsync();
    Task<Result> DonateAsync(string userId, PreparationItemDonationBatchRequest request);
}
