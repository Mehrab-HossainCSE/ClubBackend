using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackOffice;

// ---------- Non Saleble Item (legacy frmNonSalebleInventory "Inventory", table NonSalebleInventory) ----------
// Things the club keeps but does not sell (plates, blenders...); purchases and damages of them keep their stock.

public static class NonSalebleItemRules
{
    /// <summary>NonSalebleInventory.ItemName nvarchar(50).</summary>
    public const int NameMax = 50;

    /// <summary>Highest cost (decimal(18,2); the largest stored today is 65,000).</summary>
    public const decimal CostMax = 10_000_000m;
    public const string CostMaxText = "10000000";
}

public class NonSalebleItemDto
{
    /// <summary>NonSalebleInventory.Id (identity): how the page picks a row.</summary>
    public int Id { get; set; }

    /// <summary>NonSalebleInventory.ItemId: what purchases, damages and stock refer to.</summary>
    public int ItemId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public decimal CostValue { get; set; }
}

public class NonSalebleItemsResponse
{
    /// <summary>By item name, as legacy's list.</summary>
    public List<NonSalebleItemDto> Items { get; set; } = new();

    /// <summary>NonSalebleInventoryCategory, by name.</summary>
    public List<SetupOptionDto> Categories { get; set; } = new();
    public bool CanDelete { get; set; }
}

public class SaveNonSalebleItemRequest
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Item Name is required")]
    [MaxLength(NonSalebleItemRules.NameMax, ErrorMessage = "Item name can be at most 50 characters.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Select Category")]
    [Range(1, int.MaxValue, ErrorMessage = "Select Category")]
    public int? CategoryId { get; set; }

    [Required(ErrorMessage = "Cost price is required")]
    [Range(typeof(decimal), "0", NonSalebleItemRules.CostMaxText, ErrorMessage = "Cost price must be from 0 to 10,000,000.")]
    public decimal? CostValue { get; set; }
}

public enum NonSalebleSaveStatus
{
    Saved = 0,
    NameExists = 1,
    NotFound = 2,
    CategoryNotFound = 3,
}
