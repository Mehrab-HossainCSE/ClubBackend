using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>MainCategory (legacy MainCategoryUI).</summary>
public interface IMainCategoryRepository
{
    Task<List<MainCategoryDto>> GetAllAsync();

    /// <summary>Adds with the next "M" code; image null stores none.</summary>
    Task<(SetupSaveStatus Status, int Id, string Code)> InsertAsync(string name, bool allowDiscount, byte[]? image);

    /// <summary>Copies the row to MainCategory_Log first, as legacy; image null keeps the stored one.</summary>
    Task<SetupSaveStatus> UpdateAsync(int id, string name, bool allowDiscount, byte[]? image);
    Task<byte[]?> GetImageAsync(int id);
}

/// <summary>Category (legacy AddCategory).</summary>
public interface ICategoryRepository
{
    Task<List<CategoryDto>> GetAllAsync();
    Task<List<CategoryMainOptionDto>> GetMainCategoriesAsync();

    /// <summary>Adds with the next "C" code and legacy's defaults for the hidden take-away columns.</summary>
    Task<(CategorySaveStatus Status, int Id, string Code)> InsertAsync(CategoryDto category, byte[]? image);

    /// <summary>Writes only the visible columns; image null keeps the stored one.</summary>
    Task<CategorySaveStatus> UpdateAsync(CategoryDto category, byte[]? image);
    Task<byte[]?> GetImageAsync(int id);

    /// <summary>(Code, Name), or null when there is no such category.</summary>
    Task<(string Code, string Name)?> GetCodeAsync(int id);
    Task<List<UsageCount>> GetUsageAsync(string code);
    Task<bool> DeleteAsync(int id);
}

/// <summary>Brand (legacy BrandRepository).</summary>
public interface IBrandRepository
{
    Task<List<BrandDto>> GetAllAsync();
    Task<(SetupSaveStatus Status, int Id)> InsertAsync(string name, string country, string userId);
    Task<SetupSaveStatus> UpdateAsync(int id, string name, string country, string userId);
    Task<string?> GetNameAsync(int id);
    Task<List<UsageCount>> GetUsageAsync(int id);
    Task<bool> DeleteAsync(int id);
}
