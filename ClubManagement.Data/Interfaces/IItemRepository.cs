using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>Items (legacy ItemCreateUI "Item Management").</summary>
public interface IItemRepository
{
    Task<List<ItemDto>> GetAllAsync();
    Task<List<ItemCategoryOptionDto>> GetCategoriesAsync();
    Task<List<SetupOptionDto>> GetKitchensAsync();

    /// <summary>The Brand table only; "Non Brand" (0) is added by the service.</summary>
    Task<List<SetupOptionDto>> GetBrandsAsync();
    Task<bool> IsItemWisePrinterAsync();
    Task<List<string>> GetPrinterNamesAsync();

    /// <summary>Id 0 inserts with the next Item_id. PrinterName is written only when writePrinter is true.</summary>
    Task<(ItemSaveStatus Status, int Id, string ItemId)> SaveAsync(ItemDto item, bool writePrinter, string userId);

    /// <summary>The Item_id and name of the row, or null when it is gone.</summary>
    Task<(string ItemId, string Name)?> GetKeyAsync(int id);
    Task<List<UsageCount>> GetUsageAsync(string itemId);
    Task<bool> DeleteAsync(int id);
}
