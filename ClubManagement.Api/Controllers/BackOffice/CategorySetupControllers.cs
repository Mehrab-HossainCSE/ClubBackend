using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Setup > Item Setup > Main Category (legacy MainCategoryUI).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.MainCategory)]
public class MainCategoryController : SetupControllerBase
{
    private readonly IMainCategoryService _mainCategories;

    public MainCategoryController(IMainCategoryService mainCategories) => _mainCategories = mainCategories;

    [HttpGet]
    public async Task<ActionResult<List<MainCategoryDto>>> MainCategories() => Ok(await _mainCategories.GetAsync());

    [HttpGet]
    public async Task<IActionResult> Image([FromQuery] int id) => SetupImageResult.From(this, await _mainCategories.GetImageAsync(id));

    [HttpPost]
    [RequestSizeLimit(CategorySetupRules.ImageMaxBytes * 2)]
    public async Task<IActionResult> Save(SaveMainCategoryRequest request) => ToAction(await _mainCategories.SaveAsync(request));
}

/// <summary>Back Office > Setup > Item Setup > Category (legacy AddCategory "Category Management").</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.Category)]
public class CategoryController : SetupControllerBase
{
    private readonly ICategoryService _categories;

    public CategoryController(ICategoryService categories) => _categories = categories;

    [HttpGet]
    public async Task<ActionResult<CategoriesResponse>> Categories() => Ok(await _categories.GetAsync(CurrentUserId, CurrentUserIsSuperUser));

    [HttpGet]
    public async Task<IActionResult> Image([FromQuery] int id) => SetupImageResult.From(this, await _categories.GetImageAsync(id));

    [HttpPost]
    [RequestSizeLimit(CategorySetupRules.ImageMaxBytes * 2)]
    public async Task<IActionResult> Save(SaveCategoryRequest request) => ToAction(await _categories.SaveAsync(request));

    /// <summary>Needs the delete permission; refused while items, sales or other records use the category.</summary>
    [HttpPost]
    public async Task<IActionResult> Delete(DeleteByIdRequest request) =>
        ToDeleteAction(await _categories.DeleteAsync(request.Id, CurrentUserId, CurrentUserIsSuperUser));
}

/// <summary>Back Office > Setup > Item Setup > Brand Setup (legacy frmBrandSetup).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.BrandSetup)]
public class BrandSetupController : SetupControllerBase
{
    private readonly IBrandService _brands;

    public BrandSetupController(IBrandService brands) => _brands = brands;

    [HttpGet]
    public async Task<ActionResult<BrandsResponse>> Brands() => Ok(await _brands.GetAsync(CurrentUserId, CurrentUserIsSuperUser));

    [HttpPost]
    public async Task<IActionResult> Save(SaveBrandRequest request) => ToAction(await _brands.SaveAsync(request, CurrentUserId));

    /// <summary>Needs the delete permission; refused while items use the brand.</summary>
    [HttpPost]
    public async Task<IActionResult> Delete(DeleteByIdRequest request) =>
        ToDeleteAction(await _brands.DeleteAsync(request.Id, CurrentUserId, CurrentUserIsSuperUser));
}

/// <summary>A stored setup image, not cached (it changes when the page saves a new one).</summary>
internal static class SetupImageResult
{
    public static IActionResult From(ControllerBase controller, byte[]? bytes)
    {
        if (bytes is not { Length: > 0 })
            return controller.NotFound();
        controller.Response.Headers.CacheControl = "no-store";
        return controller.File(bytes, Sniff(bytes));
    }

    private static string Sniff(byte[] b)
    {
        if (b.Length > 3 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return "image/png";
        if (b.Length > 2 && b[0] == 0xFF && b[1] == 0xD8) return "image/jpeg";
        if (b.Length > 2 && b[0] == 0x47 && b[1] == 0x49 && b[2] == 0x46) return "image/gif";
        if (b.Length > 1 && b[0] == 0x42 && b[1] == 0x4D) return "image/bmp";
        return "application/octet-stream";
    }
}
