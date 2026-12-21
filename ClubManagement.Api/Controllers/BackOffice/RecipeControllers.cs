using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>The three Recipe Management pages share these actions; each controller carries its own menu.</summary>
public abstract class RecipeControllerBase : SetupControllerBase
{
    private readonly IRecipeService _recipes;
    private readonly RecipeKind _kind;

    protected RecipeControllerBase(IRecipeService recipes, RecipeKind kind)
    {
        _recipes = recipes;
        _kind = kind;
    }

    /// <summary>What the page chooses from: the items, options or add-ons, raw material groups and raw materials.</summary>
    [HttpGet]
    public async Task<ActionResult<RecipeSetupResponse>> Setup() => Ok(await _recipes.GetSetupAsync(_kind));

    /// <summary>The saved recipe of one item, option or add-on (no lines when it has none yet).</summary>
    [HttpGet]
    public async Task<IActionResult> Recipe([FromQuery] string ownerId) => ToAction(await _recipes.GetRecipeAsync(_kind, ownerId));

    /// <summary>Replaces the recipe with the lines sent.</summary>
    [HttpPost]
    public async Task<IActionResult> Save(SaveRecipeRequest request) => ToAction(await _recipes.SaveAsync(_kind, request, CurrentUserId));
}

/// <summary>Back Office > Setup > Item Setup > Recipe Management > Item Recipe Management (legacy frmItemRecipeManagement).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.ItemRecipe)]
public class ItemRecipeController : RecipeControllerBase
{
    public ItemRecipeController(IRecipeService recipes) : base(recipes, RecipeKind.Item) { }
}

/// <summary>Back Office > Setup > Item Setup > Recipe Management > Option Recipe Management (legacy frmOptionsRecipeManagement).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.OptionRecipe)]
public class OptionRecipeController : RecipeControllerBase
{
    public OptionRecipeController(IRecipeService recipes) : base(recipes, RecipeKind.Option) { }
}

/// <summary>Back Office > Setup > Item Setup > Recipe Management > Addons Recipe Management (legacy frmAddonsRecipe).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.AddonsRecipe)]
public class AddonsRecipeController : RecipeControllerBase
{
    public AddonsRecipeController(IRecipeService recipes) : base(recipes, RecipeKind.Addon) { }
}
