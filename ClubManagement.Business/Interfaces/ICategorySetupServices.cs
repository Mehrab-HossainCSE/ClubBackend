using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

/// <summary>Main Category: the top level above categories (legacy MainCategoryUI).</summary>
public interface IMainCategoryService
{
    Task<List<MainCategoryDto>> GetAsync();
    Task<Result<MainCategoryDto>> SaveAsync(SaveMainCategoryRequest request);
    Task<byte[]?> GetImageAsync(int id);
}

/// <summary>Category: what items are grouped by on the sales screen (legacy AddCategory).</summary>
public interface ICategoryService
{
    Task<CategoriesResponse> GetAsync(string userId, bool isSuperUser);
    Task<Result<CategoryDto>> SaveAsync(SaveCategoryRequest request);
    Task<Result> DeleteAsync(int id, string userId, bool isSuperUser);
    Task<byte[]?> GetImageAsync(int id);
}

/// <summary>Brand: chosen on an item (legacy frmBrandSetup).</summary>
public interface IBrandService
{
    Task<BrandsResponse> GetAsync(string userId, bool isSuperUser);
    Task<Result<BrandDto>> SaveAsync(SaveBrandRequest request, string userId);
    Task<Result> DeleteAsync(int id, string userId, bool isSuperUser);
}
