using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>An image sent by a setup page: base64 JPEG or PNG, optionally as a data URL.</summary>
internal static class SetupImage
{
    /// <summary>Null bytes when no image was sent (the stored one is kept). Returns the message to show, or null.</summary>
    public static string? Read(string? text, out byte[]? bytes)
    {
        bytes = null;
        var value = text?.Trim();
        if (string.IsNullOrEmpty(value))
            return null;

        var comma = value.IndexOf(',');
        if (value.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma > 0)
            value = value[(comma + 1)..];

        byte[] data;
        try
        {
            data = Convert.FromBase64String(value);
        }
        catch (FormatException)
        {
            return "The image could not be read. Choose the picture again.";
        }

        if (data.Length == 0)
            return null;
        if (data.Length > CategorySetupRules.ImageMaxBytes)
            return "The image is too large. Choose a smaller picture.";

        var isJpeg = data.Length > 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF;
        var isPng = data.Length > 8 && data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47;
        if (!isJpeg && !isPng)
            return "The image must be a JPEG or PNG picture.";

        bytes = data;
        return null;
    }
}

/// <summary>
/// Main Category: legacy MainCategoryUI ("Add Main Category"). Legacy has no Delete and no checks at all; the web
/// requires a name and keeps names unique. Every update is copied to MainCategory_Log first, as legacy did.
/// </summary>
public class MainCategoryService : IMainCategoryService
{
    private readonly IMainCategoryRepository _mainCategories;

    public MainCategoryService(IMainCategoryRepository mainCategories)
    {
        _mainCategories = mainCategories;
    }

    public Task<List<MainCategoryDto>> GetAsync() => _mainCategories.GetAllAsync();

    public Task<byte[]?> GetImageAsync(int id) => _mainCategories.GetImageAsync(id);

    public async Task<Result<MainCategoryDto>> SaveAsync(SaveMainCategoryRequest request)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
            return Result<MainCategoryDto>.Fail("Enter the main category name.");
        if (name.Length > CategorySetupRules.NameMax)
            return Result<MainCategoryDto>.Fail($"Main category name can be at most {CategorySetupRules.NameMax} characters.");
        var problem = SetupImage.Read(request.Image, out var image);
        if (problem is not null)
            return Result<MainCategoryDto>.Fail(problem);

        var saved = new MainCategoryDto { Name = name, AllowDiscount = request.AllowDiscount, HasImage = image is not null };
        SetupSaveStatus status;
        if (request.Id is > 0)
        {
            saved.Id = request.Id.Value;
            status = await _mainCategories.UpdateAsync(saved.Id, name, request.AllowDiscount, image);
        }
        else
        {
            (status, saved.Id, saved.Code) = await _mainCategories.InsertAsync(name, request.AllowDiscount, image);
        }

        return status switch
        {
            SetupSaveStatus.Saved => SetupRules.Saved(saved, "Saved Successfully...."),
            SetupSaveStatus.NameExists => Result<MainCategoryDto>.Fail($"A main category named \"{name}\" already exists."),
            _ => Result<MainCategoryDto>.Fail("This main category was not found. Reload the page and try again."),
        };
    }
}

/// <summary>
/// Category: legacy AddCategory ("Category Management"). Same required name and messages; VAT and service charge
/// are percentages (empty = 0, as legacy). The main category legacy hid (always the first by name) is chosen on the
/// page. Names are unique. Delete needs UsersSM.isDeletePermission, as legacy; legacy refused only a category with
/// items, the web also refuses one that sales, options or other records refer to.
/// </summary>
public class CategoryService : ICategoryService
{
    private readonly ICategoryRepository _categories;
    private readonly IUserPermissionRepository _permissions;

    public CategoryService(ICategoryRepository categories, IUserPermissionRepository permissions)
    {
        _categories = categories;
        _permissions = permissions;
    }

    public async Task<CategoriesResponse> GetAsync(string userId, bool isSuperUser) => new()
    {
        Categories = await _categories.GetAllAsync(),
        MainCategories = await _categories.GetMainCategoriesAsync(),
        CanDelete = await CanDeleteAsync(userId, isSuperUser),
    };

    public Task<byte[]?> GetImageAsync(int id) => _categories.GetImageAsync(id);

    public async Task<Result<CategoryDto>> SaveAsync(SaveCategoryRequest request)
    {
        var mainCategory = request.MainCategoryCode?.Trim() ?? string.Empty;
        if (mainCategory.Length == 0)
            return Result<CategoryDto>.Fail("Select the main category.");
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
            return Result<CategoryDto>.Fail("Category Name is Empty!");
        if (name.Length > CategorySetupRules.NameMax)
            return Result<CategoryDto>.Fail($"Category name can be at most {CategorySetupRules.NameMax} characters.");

        var problem = SetupRules.CheckPercent(request.Vat, "VAT", out var vat);
        if (problem is not null)
            return Result<CategoryDto>.Fail(problem);
        problem = CheckServiceCharge(request.ServiceCharge, out var serviceCharge);
        if (problem is not null)
            return Result<CategoryDto>.Fail(problem);
        problem = SetupImage.Read(request.Image, out var image);
        if (problem is not null)
            return Result<CategoryDto>.Fail(problem);

        var category = new CategoryDto
        {
            Id = request.Id is > 0 ? request.Id.Value : 0,
            MainCategoryCode = mainCategory,
            Name = name,
            Vat = vat,
            ServiceCharge = serviceCharge,
            HasImage = image is not null,
        };

        CategorySaveStatus status;
        if (category.Id > 0)
            status = await _categories.UpdateAsync(category, image);
        else
            (status, category.Id, category.Code) = await _categories.InsertAsync(category, image);

        return status switch
        {
            CategorySaveStatus.Saved => SetupRules.Saved(category, "Saved Successfully...."),
            CategorySaveStatus.NameExists => Result<CategoryDto>.Fail($"A category named \"{name}\" already exists."),
            CategorySaveStatus.MainCategoryNotFound => Result<CategoryDto>.Fail("The main category was not found. Reload the page and try again."),
            _ => Result<CategoryDto>.Fail("This category was not found. Reload the page and try again."),
        };
    }

    public async Task<Result> DeleteAsync(int id, string userId, bool isSuperUser)
    {
        if (!await CanDeleteAsync(userId, isSuperUser))
            return Result.Fail("Permission Deny");

        var row = await _categories.GetCodeAsync(id);
        if (row is not { } category)
            return Result.Fail("This category was not found. Reload the page and try again.");

        var usage = await _categories.GetUsageAsync(category.Code);
        if (usage.Count > 0)
            return Result.Fail($"\"{category.Name.Trim()}\" is in use and can't be deleted: {SetupRules.UsageText(usage)}.");

        return await _categories.DeleteAsync(id)
            ? Result.Success("Data Deleted Successfully")
            : Result.Fail("This category was not found. Reload the page and try again.");
    }

    /// <summary>Category.ServiceCharge is decimal(18,2): 0 to 100, at most 2 decimals; empty is 0.</summary>
    private static string? CheckServiceCharge(decimal? value, out decimal percent)
    {
        percent = value ?? 0m;
        if (percent < 0 || percent > 100)
            return "Service charge must be from 0 to 100.";
        if (decimal.Round(percent, 2) != percent)
            return "Service charge can have at most 2 decimal places.";
        return null;
    }

    private async Task<bool> CanDeleteAsync(string userId, bool isSuperUser) =>
        isSuperUser || await _permissions.HasDeletePermissionAsync(userId);
}

/// <summary>
/// Brand: legacy frmBrandSetup (same required name and messages; country optional). Names are unique on the web.
/// Delete needs UsersSM.isDeletePermission, as legacy; a brand that items use is not deleted (legacy deleted it and
/// left the items pointing at nothing).
/// </summary>
public class BrandService : IBrandService
{
    private const int UserMax = 100;   // Brand.CreateBy

    private readonly IBrandRepository _brands;
    private readonly IUserPermissionRepository _permissions;

    public BrandService(IBrandRepository brands, IUserPermissionRepository permissions)
    {
        _brands = brands;
        _permissions = permissions;
    }

    public async Task<BrandsResponse> GetAsync(string userId, bool isSuperUser) => new()
    {
        Brands = await _brands.GetAllAsync(),
        CanDelete = await CanDeleteAsync(userId, isSuperUser),
    };

    public async Task<Result<BrandDto>> SaveAsync(SaveBrandRequest request, string userId)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
            return Result<BrandDto>.Fail("Please Input Brand Name");
        if (name.Length > CategorySetupRules.NameMax)
            return Result<BrandDto>.Fail($"Brand name can be at most {CategorySetupRules.NameMax} characters.");
        var problem = SetupRules.CheckLength(request.Country, CategorySetupRules.NameMax, "Brand country", out var country);
        if (problem is not null)
            return Result<BrandDto>.Fail(problem);

        var user = SetupRules.FitUser(userId, UserMax);
        var brand = new BrandDto { Name = name, Country = country };
        SetupSaveStatus status;
        if (request.Id is > 0)
        {
            brand.Id = request.Id.Value;
            status = await _brands.UpdateAsync(brand.Id, name, country, user);
        }
        else
        {
            (status, brand.Id) = await _brands.InsertAsync(name, country, user);
        }

        return status switch
        {
            SetupSaveStatus.Saved => SetupRules.Saved(brand, "Data Saved Successfully"),
            SetupSaveStatus.NameExists => Result<BrandDto>.Fail($"A brand named \"{name}\" already exists."),
            _ => Result<BrandDto>.Fail("This brand was not found. Reload the page and try again."),
        };
    }

    public async Task<Result> DeleteAsync(int id, string userId, bool isSuperUser)
    {
        if (!await CanDeleteAsync(userId, isSuperUser))
            return Result.Fail("Permission Deny");

        var name = await _brands.GetNameAsync(id);
        if (name is null)
            return Result.Fail("This brand was not found. Reload the page and try again.");

        var usage = await _brands.GetUsageAsync(id);
        if (usage.Count > 0)
            return Result.Fail($"\"{name.Trim()}\" is in use and can't be deleted: {SetupRules.UsageText(usage)}.");

        return await _brands.DeleteAsync(id)
            ? Result.Success("Data Deleted Successfully")
            : Result.Fail("This brand was not found. Reload the page and try again.");
    }

    private async Task<bool> CanDeleteAsync(string userId, bool isSuperUser) =>
        isSuperUser || await _permissions.HasDeletePermissionAsync(userId);
}
