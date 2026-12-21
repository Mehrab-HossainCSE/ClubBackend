using ClubManagement.Models.BackOffice;
namespace ClubManagement.Data.Interfaces;
public interface IPreparationItemRepository
{
    Task<PreparationItemOperationData> GetProductionDataAsync();
    Task<PreparationItemProductionPreview?> GetProductionPreviewAsync(int itemId, decimal batchQty);
    Task<string?> SaveProductionAsync(string userId, SavePreparationItemProductionRequest request);
    Task<PreparationItemDonationData> GetDonationDataAsync();
    Task<bool> DonateAsync(string userId, PreparationItemDonationBatchRequest request);
}
