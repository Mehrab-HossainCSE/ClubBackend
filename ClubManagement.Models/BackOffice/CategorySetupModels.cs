using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackOffice;

// ---------- Main Category (legacy MainCategoryUI "Add Main Category", table MainCategory) ----------

public class MainCategoryDto
{
    /// <summary>MainCategory.ID (identity).</summary>
    public int Id { get; set; }

    /// <summary>MainCategory.MainCategory_Id, the code legacy shows ("M1") and Category.MainCategory_Id holds.</summary>
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>MainCategory.AllowDiscount = 'Y' (NULL counts as 'N', as legacy).</summary>
    public bool AllowDiscount { get; set; }
    public bool HasImage { get; set; }

    /// <summary>Categories under the main category.</summary>
    public int CategoryCount { get; set; }
}

/// <summary>
/// No Id adds a main category; an Id updates it. Image is a base64 JPEG or PNG the page has already
/// shrunk to legacy's thumbnail size; null keeps the stored image (legacy did the same with no file chosen).
/// </summary>
public class SaveMainCategoryRequest
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Enter the main category name.")]
    [MaxLength(CategorySetupRules.NameMax, ErrorMessage = "Main category name can be at most 100 characters.")]
    public string Name { get; set; } = string.Empty;

    public bool AllowDiscount { get; set; }

    public string? Image { get; set; }
}

// ---------- Category (legacy AddCategory "Category Management", table Category) ----------

public class CategoryDto
{
    /// <summary>Category.ID (identity).</summary>
    public int Id { get; set; }

    /// <summary>Category.Category_Id ("C1"), what Items.Item_CategoryId holds.</summary>
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string MainCategoryCode { get; set; } = string.Empty;
    public string MainCategoryName { get; set; } = string.Empty;

    /// <summary>Category.CategoryVAT (money, NULL as 0).</summary>
    public decimal Vat { get; set; }

    /// <summary>Category.ServiceCharge (decimal(18,2), NULL as 0).</summary>
    public decimal ServiceCharge { get; set; }
    public bool HasImage { get; set; }

    /// <summary>Items in the category.</summary>
    public int ItemCount { get; set; }
}

public class CategoriesResponse
{
    /// <summary>By name, as legacy's grid.</summary>
    public List<CategoryDto> Categories { get; set; } = new();

    /// <summary>By name, as legacy's (hidden) main category list; the first is legacy's default.</summary>
    public List<CategoryMainOptionDto> MainCategories { get; set; } = new();

    /// <summary>UsersSM.isDeletePermission = 'Y' (legacy shows Delete only then).</summary>
    public bool CanDelete { get; set; }
}

public class CategoryMainOptionDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

/// <summary>No Id adds a category; an Id updates it. Empty VAT and service charge save as 0, as legacy.</summary>
public class SaveCategoryRequest
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Select the main category.")]
    [MaxLength(20, ErrorMessage = "Select the main category.")]
    public string MainCategoryCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Category Name is Empty!")]
    [MaxLength(CategorySetupRules.NameMax, ErrorMessage = "Category name can be at most 100 characters.")]
    public string Name { get; set; } = string.Empty;

    [Range(typeof(decimal), "0", "100", ErrorMessage = "VAT must be from 0 to 100.")]
    public decimal? Vat { get; set; }

    [Range(typeof(decimal), "0", "100", ErrorMessage = "Service charge must be from 0 to 100.")]
    public decimal? ServiceCharge { get; set; }

    /// <summary>As SaveMainCategoryRequest.Image.</summary>
    public string? Image { get; set; }
}

public enum CategorySaveStatus
{
    Saved = 0,
    NameExists = 1,
    NotFound = 2,
    MainCategoryNotFound = 3
}

// ---------- Brand (legacy frmBrandSetup / BrandRepository, table Brand) ----------

public class BrandDto
{
    /// <summary>Brand.BrandId (decimal, no identity: legacy gives MAX + 1). 0 is the Item page's "Non Brand".</summary>
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;

    /// <summary>Items with this brand.</summary>
    public int ItemCount { get; set; }
}

public class BrandsResponse
{
    /// <summary>By BrandId, as legacy (SELECT * FROM BRAND).</summary>
    public List<BrandDto> Brands { get; set; } = new();
    public bool CanDelete { get; set; }
}

public class SaveBrandRequest
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Please Input Brand Name")]
    [MaxLength(CategorySetupRules.NameMax, ErrorMessage = "Brand name can be at most 100 characters.")]
    public string Name { get; set; } = string.Empty;

    [MaxLength(CategorySetupRules.NameMax, ErrorMessage = "Brand country can be at most 100 characters.")]
    public string? Country { get; set; }
}

/// <summary>Limits the API and the pages share.</summary>
public static class CategorySetupRules
{
    /// <summary>MainCategory_Name, Category_Name, BrandName and BrandCountry are nvarchar(100).</summary>
    public const int NameMax = 100;

    /// <summary>
    /// Largest image accepted. The page sends legacy's 130 x 170 thumbnail (a few KB); the limit only stops
    /// something else being stored in the image column.
    /// </summary>
    public const int ImageMaxBytes = 512 * 1024;
}
