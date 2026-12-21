using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Recipe Management: legacy frmItemRecipeManagement, frmOptionsRecipeManagement and frmAddonsRecipe (same checks
/// and messages, spelling fixed). A recipe is saved whole: at least one line, one line per raw material, each
/// quantity above 0, standard quantity above 0. Empty other cost and percent save as 0 (legacy failed on empty).
/// </summary>
public class RecipeService : IRecipeService
{
    private const int UserMax = 50;   // CreateBy / UpdateBy nvarchar(50)

    private readonly IRecipeRepository _recipes;

    public RecipeService(IRecipeRepository recipes)
    {
        _recipes = recipes;
    }

    public async Task<RecipeSetupResponse> GetSetupAsync(RecipeKind kind) => new()
    {
        Owners = await _recipes.GetOwnersAsync(kind),
        Categories = kind == RecipeKind.Item ? await _recipes.GetItemCategoriesAsync() : new List<ItemCategoryOptionDto>(),
        Groups = await _recipes.GetGroupsAsync(),
        RawMaterials = await _recipes.GetRawMaterialsAsync(),
    };

    public async Task<Result<RecipeDto>> GetRecipeAsync(RecipeKind kind, string ownerId)
    {
        var id = ownerId?.Trim() ?? string.Empty;
        if (id.Length == 0 || id.Length > RecipeRules.OwnerIdMax || !await _recipes.OwnerExistsAsync(kind, id))
            return Result<RecipeDto>.Fail($"This {Noun(kind)} was not found. Reload the page and try again.");
        return Result<RecipeDto>.Success(await _recipes.GetRecipeAsync(kind, id));
    }

    public async Task<Result<RecipeDto>> SaveAsync(RecipeKind kind, SaveRecipeRequest request, string userId)
    {
        var ownerId = request.OwnerId?.Trim() ?? string.Empty;
        if (ownerId.Length == 0 || ownerId.Length > RecipeRules.OwnerIdMax)
            return Result<RecipeDto>.Fail("Select Product");

        var lines = request.Lines ?? new List<SaveRecipeLineRequest>();
        if (lines.Count == 0)
            return Result<RecipeDto>.Fail("No data for save");
        if (lines.Count > RecipeRules.LinesMax)
            return Result<RecipeDto>.Fail($"A recipe can have at most {RecipeRules.LinesMax} raw materials.");

        var seen = new HashSet<int>();
        var cleaned = new List<(int RawMaterialId, decimal RecipeQty)>();
        foreach (var line in lines)
        {
            if (line is null || line.RawMaterialId <= 0)
                return Result<RecipeDto>.Fail("Select Raw material");
            if (line.RecipeQty is not { } qty || qty == 0)
                return Result<RecipeDto>.Fail("Enter recipe quantity");
            var problem = CheckAmount(qty, RecipeRules.QtyMax, "Recipe quantity");
            if (problem is not null)
                return Result<RecipeDto>.Fail(problem);
            if (!seen.Add(line.RawMaterialId))
                return Result<RecipeDto>.Fail("This record already entered");
            cleaned.Add((line.RawMaterialId, qty));
        }

        if (request.StandardQty is not { } standardQty || standardQty == 0)
            return Result<RecipeDto>.Fail("Enter standard qty");
        var amountProblem = CheckAmount(standardQty, RecipeRules.QtyMax, "Standard quantity")
                            ?? CheckAmount(request.OtherCost ?? 0m, RecipeRules.CostMax, "Other cost")
                            ?? CheckAmount(request.OtherCostPercent ?? 0m, RecipeRules.PercentMax, "Other cost percent");
        if (amountProblem is not null)
            return Result<RecipeDto>.Fail(amountProblem);

        var (status, missing) = await _recipes.SaveAsync(kind, ownerId, standardQty, request.OtherCost ?? 0m,
            request.OtherCostPercent ?? 0m, cleaned, SetupRules.FitUser(userId, UserMax));
        return status switch
        {
            RecipeSaveStatus.Saved => SetupRules.Saved(await _recipes.GetRecipeAsync(kind, ownerId), "Saved successfully"),
            RecipeSaveStatus.RawMaterialNotFound => Result<RecipeDto>.Fail(
                $"A raw material in this recipe (ID {missing}) no longer exists. Remove it and save again."),
            _ => Result<RecipeDto>.Fail($"This {Noun(kind)} was not found. Reload the page and try again."),
        };
    }

    private static string Noun(RecipeKind kind) => kind switch
    {
        RecipeKind.Item => "item",
        RecipeKind.Option => "option",
        _ => "add-on",
    };

    /// <summary>A money value from 0 to max with at most 4 decimals; null when valid.</summary>
    private static string? CheckAmount(decimal value, decimal max, string label)
    {
        if (value < 0 || value > max)
            return $"{label} must be from 0 to {max:#,0}.";
        if (decimal.Round(value, RecipeRules.Decimals) != value)
            return $"{label} can have at most {RecipeRules.Decimals} decimal places.";
        return null;
    }
}
