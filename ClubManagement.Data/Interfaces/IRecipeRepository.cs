using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>ItemRecipe, OptionsRecipe and AddonsRecipe (legacy Recipe Management forms).</summary>
public interface IRecipeRepository
{
    Task<List<RecipeOwnerDto>> GetOwnersAsync(RecipeKind kind);
    Task<List<ItemCategoryOptionDto>> GetItemCategoriesAsync();
    Task<List<SetupOptionDto>> GetGroupsAsync();
    Task<List<RecipeRawMaterialDto>> GetRawMaterialsAsync();
    Task<bool> OwnerExistsAsync(RecipeKind kind, string ownerId);
    Task<RecipeDto> GetRecipeAsync(RecipeKind kind, string ownerId);
    Task<List<RecipeReportRow>> GetItemRecipeReportAsync(string categoryId, string itemId);

    /// <summary>Replaces the owner's lines with these (one per raw material) in one transaction.</summary>
    Task<(RecipeSaveStatus Status, int MissingRawMaterialId)> SaveAsync(
        RecipeKind kind, string ownerId, decimal standardQty, decimal otherCost, decimal otherCostPercent,
        IReadOnlyList<(int RawMaterialId, decimal RecipeQty)> lines, string userId);
}
