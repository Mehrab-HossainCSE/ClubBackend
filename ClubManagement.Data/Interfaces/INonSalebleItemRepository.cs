using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>NonSalebleInventory (legacy frmNonSalebleInventory, Back Office "Non Saleble Item").</summary>
public interface INonSalebleItemRepository
{
    Task<List<NonSalebleItemDto>> GetAllAsync();
    Task<List<SetupOptionDto>> GetCategoriesAsync();

    /// <summary>Id 0 inserts; ItemId is given out by the repository.</summary>
    Task<(NonSalebleSaveStatus Status, int Id, int ItemId, string CategoryName)> SaveAsync(int id, string name, int categoryId, decimal costValue, string userId);

    /// <summary>The ItemId and name of the row, or null when it is gone.</summary>
    Task<(int ItemId, string Name)?> GetKeyAsync(int id);
    Task<List<UsageCount>> GetUsageAsync(int itemId);
    Task<bool> DeleteAsync(int id);
}
