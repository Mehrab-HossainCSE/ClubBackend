using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackOffice;

// ---------- Item (legacy ItemCreateUI "Item Management", table Items) ----------

public class ItemDto
{
    /// <summary>Items.ID (identity): how the page picks a row.</summary>
    public int Id { get; set; }

    /// <summary>Items.Item_id, the number sales, recipes and options refer to ("668").</summary>
    public string ItemId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>Items.Item_name_invoice ("Item Name 2" on the legacy form).</summary>
    public string NameInvoice { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;

    /// <summary>Items.Department holds the Department (kitchen) ID as text; null when it is not a number.</summary>
    public int? KitchenId { get; set; }
    public string KitchenName { get; set; } = string.Empty;
    public decimal RegularPrice { get; set; }
    public decimal HhPrice { get; set; }
    public decimal VatPercent { get; set; }
    public decimal SdPercent { get; set; }
    public decimal ProfitPercent { get; set; }

    /// <summary>0 is legacy's "Non Brand".</summary>
    public int BrandId { get; set; }
    public string BrandName { get; set; } = string.Empty;
    public string PrinterName { get; set; } = string.Empty;
    public bool IsDiscountApplicable { get; set; }
    public bool IsOptionsAvailable { get; set; }
    public bool IsInventory { get; set; }
    public bool IsHhApplicable { get; set; }
    public bool IsActive { get; set; }
    public bool IsPreProduction { get; set; }
}

/// <summary>A category: its id is text (Category.Category_Id, "C14").</summary>
public class ItemCategoryOptionDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public class ItemsResponse
{
    /// <summary>By item name, as legacy's list.</summary>
    public List<ItemDto> Items { get; set; } = new();
    public List<ItemCategoryOptionDto> Categories { get; set; } = new();

    /// <summary>Departments, shown as "Kitchen" on the legacy form.</summary>
    public List<SetupOptionDto> Kitchens { get; set; } = new();

    /// <summary>"Non Brand" (0) first, then the Brand table.</summary>
    public List<SetupOptionDto> Brands { get; set; } = new();

    /// <summary>SoftwareConfiguration.ItemWisePrinter = 'Y': the form shows the item printer and requires it.</summary>
    public bool ItemWisePrinter { get; set; }

    /// <summary>Printer names already used by kitchens, areas and items, offered as suggestions.</summary>
    public List<string> PrinterNames { get; set; } = new();

    /// <summary>UsersSM.isDeletePermission = 'Y' (legacy shows Delete only then).</summary>
    public bool CanDelete { get; set; }
}

/// <summary>
/// No Id adds an item; an Id updates it. Empty HH price, VAT, SD and profit save as 0, as legacy.
/// PrinterName is only read when item-wise printers are on.
/// </summary>
public class SaveItemRequest
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Category is required")]
    [MaxLength(ItemRules.CategoryIdMax, ErrorMessage = "Category is required")]
    public string CategoryId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Kitchen is required")]
    [Range(1, int.MaxValue, ErrorMessage = "Kitchen is required")]
    public int? KitchenId { get; set; }

    [Required(ErrorMessage = "Item name is required")]
    [MaxLength(ItemRules.NameMax, ErrorMessage = "Item name can be at most 200 characters.")]
    public string Name { get; set; } = string.Empty;

    [MaxLength(ItemRules.NameMax, ErrorMessage = "Item name 2 can be at most 200 characters.")]
    public string? NameInvoice { get; set; }

    [Required(ErrorMessage = "Regular price is required")]
    [Range(typeof(decimal), "0", ItemRules.PriceMaxText, ErrorMessage = "Regular price must be from 0 to 10,000,000.")]
    public decimal? RegularPrice { get; set; }

    [Range(typeof(decimal), "0", ItemRules.PriceMaxText, ErrorMessage = "HH price must be from 0 to 10,000,000.")]
    public decimal? HhPrice { get; set; }

    [Range(typeof(decimal), "0", "100", ErrorMessage = "VAT must be from 0 to 100.")]
    public decimal? VatPercent { get; set; }

    [Range(typeof(decimal), "0", "100", ErrorMessage = "SD must be from 0 to 100.")]
    public decimal? SdPercent { get; set; }

    [Range(typeof(decimal), "0", ItemRules.ProfitMaxText, ErrorMessage = "Profit percent must be from 0 to 1,000.")]
    public decimal? ProfitPercent { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Choose a brand.")]
    public int? BrandId { get; set; }

    [MaxLength(ItemRules.PrinterMax, ErrorMessage = "Printer name can be at most 255 characters.")]
    public string? PrinterName { get; set; }

    public bool IsDiscountApplicable { get; set; }
    public bool IsOptionsAvailable { get; set; }
    public bool IsInventory { get; set; }
    public bool IsHhApplicable { get; set; }
    public bool IsActive { get; set; }
    public bool IsPreProduction { get; set; }
}

/// <summary>Limits the API and the page share (the page repeats them in item.component.ts).</summary>
public static class ItemRules
{
    /// <summary>Items.Item_name varchar(200) and Item_name_invoice nvarchar(200).</summary>
    public const int NameMax = 200;

    /// <summary>Items.Item_CategoryId nchar(10).</summary>
    public const int CategoryIdMax = 10;

    /// <summary>Same limit as the kitchen printer name.</summary>
    public const int PrinterMax = 255;

    /// <summary>Highest price (decimal(18,2); the largest stored today is 25,000).</summary>
    public const decimal PriceMax = 10_000_000m;
    public const string PriceMaxText = "10000000";

    /// <summary>Highest profit percent (the largest stored today is 350).</summary>
    public const decimal ProfitMax = 1_000m;
    public const string ProfitMaxText = "1000";

    /// <summary>Prices and percents are decimal(18,2).</summary>
    public const int Decimals = 2;

    /// <summary>
    /// Characters Windows-1252 has beyond Latin-1: with Latin-1 (U+0020-U+007E, U+00A0-U+00FF) these are what
    /// Items.Item_name (varchar, SQL_Latin1_General_CP1_CI_AS) can store. Anything else is saved as "?".
    /// </summary>
    private const string Cp1252Extras = "€‚ƒ„…†‡ˆ‰Š‹ŒŽ‘’“”•–—˜™š›œžŸ";

    /// <summary>True when every character survives the varchar column.</summary>
    public static bool FitsItemName(string text) =>
        text.All(c => c is >= ' ' and <= '~' || c is >= ' ' and <= 'ÿ' || Cp1252Extras.Contains(c));
}

public enum ItemSaveStatus
{
    Saved = 0,
    NotFound = 2,
    CategoryNotFound = 3,
    KitchenNotFound = 4,
    BrandNotFound = 5
}
