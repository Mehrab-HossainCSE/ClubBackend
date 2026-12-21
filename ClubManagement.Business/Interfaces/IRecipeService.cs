using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

/// <summary>Recipe Management: the raw materials one item, option or add-on uses.</summary>
public interface IRecipeService
{
    Task<RecipeSetupResponse> GetSetupAsync(RecipeKind kind);
    Task<Result<RecipeDto>> GetRecipeAsync(RecipeKind kind, string ownerId);
    Task<Result<RecipeDto>> SaveAsync(RecipeKind kind, SaveRecipeRequest request, string userId);
}
