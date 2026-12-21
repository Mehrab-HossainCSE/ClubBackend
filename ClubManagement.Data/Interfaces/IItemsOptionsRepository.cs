using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>ItemsOptions (legacy frmItemsOptionsSetup "Items Options Setup").</summary>
public interface IItemsOptionsRepository
{
    Task<List<ItemCategoryOptionDto>> GetCategoriesAsync();
    Task<List<ItemsOptionsItemDto>> GetItemsAsync();
    Task<List<ItemsOptionsOptionDto>> GetOptionsAsync();

    /// <summary>Null when the item does not exist.</summary>
    Task<ItemOptionGroupsResponse?> GetGroupsAsync(string itemId);

    /// <summary>
    /// A null groupName adds a new group with the next name; otherwise the group's options are replaced
    /// (removed ones deleted, kept ones updated only when the limits change, new ones inserted) in one transaction.
    /// </summary>
    Task<(ItemOptionGroupSaveStatus Status, string GroupName)> SaveAsync(
        string itemId, string? groupName, int minOption, int maxOption, IReadOnlyList<string> optionIds, string userId);

    /// <summary>Sale lines (and open orders) naming the group.</summary>
    Task<List<UsageCount>> GetUsageAsync(string groupName);

    /// <summary>False when the item has no such group.</summary>
    Task<bool> DeleteAsync(string itemId, string groupName);
}
