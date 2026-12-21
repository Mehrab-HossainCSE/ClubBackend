using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackOffice;

// ---------- Recipe Management (legacy frmItemRecipeManagement, frmOptionsRecipeManagement, frmAddonsRecipe) ----------

/// <summary>What a recipe belongs to: an item (ItemRecipe), an option (OptionsRecipe) or an add-on (AddonsRecipe).</summary>
public enum RecipeKind
{
    Item = 0,
    Option = 1,
    Addon = 2
}

/// <summary>An item, option or add-on a recipe can be made for, with the prices the legacy form showed.</summary>
public class RecipeOwnerDto
{
    /// <summary>Items.Item_id, Options.OptionsID or AddonsSetup.AddonsID.</summary>
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>Items only: the category the legacy form chose first.</summary>
    public string? CategoryId { get; set; }
    public decimal RegularPrice { get; set; }

    /// <summary>Null for add-ons (they have one price).</summary>
    public decimal? HhPrice { get; set; }
    public decimal ProfitPercent { get; set; }
}

/// <summary>A raw material as a recipe line uses it: recipe unit and the cost of one recipe unit.</summary>
public class RecipeRawMaterialDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int GroupId { get; set; }
    public int UnitId { get; set; }
    public string UnitName { get; set; } = string.Empty;

    /// <summary>
    /// Stock CPU / conversion rate (what sales are costed at), or RawMeterial.ReceipeCPU when the raw material has
    /// no stock row yet.
    /// </summary>
    public decimal RecipeCpu { get; set; }
}

public class RecipeSetupResponse
{
    /// <summary>Items: active inventory items. Options and add-ons: inventory ones. By name.</summary>
    public List<RecipeOwnerDto> Owners { get; set; } = new();

    /// <summary>Items only: categories that have active inventory items.</summary>
    public List<ItemCategoryOptionDto> Categories { get; set; } = new();
    public List<SetupOptionDto> Groups { get; set; } = new();
    public List<RecipeRawMaterialDto> RawMaterials { get; set; } = new();
}

public class RecipeLineDto
{
    public int RawMaterialId { get; set; }
    public string RawMaterialName { get; set; } = string.Empty;
    public int GroupId { get; set; }
    public decimal RecipeQty { get; set; }

    /// <summary>The unit saved with the line (a line keeps its unit when the raw material's recipe unit changes later).</summary>
    public int? UnitId { get; set; }
    public string UnitName { get; set; } = string.Empty;
    public decimal RecipeCpu { get; set; }
}

public class RecipeDto
{
    public string OwnerId { get; set; } = string.Empty;
    public decimal StandardQty { get; set; } = 1m;
    public decimal OtherCost { get; set; }
    public decimal OtherCostPercent { get; set; }
    public List<RecipeLineDto> Lines { get; set; } = new();
}

public class SaveRecipeLineRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Select Raw material")]
    public int RawMaterialId { get; set; }

    [Required(ErrorMessage = "Enter recipe quantity")]
    [Range(typeof(decimal), "0", RecipeRules.QtyMaxText, ErrorMessage = "Recipe quantity must be from 0 to 100,000.")]
    public decimal? RecipeQty { get; set; }
}

/// <summary>The whole recipe of one item, option or add-on: what is sent replaces what is saved.</summary>
public class SaveRecipeRequest
{
    [Required(ErrorMessage = "Select Product")]
    [MaxLength(RecipeRules.OwnerIdMax, ErrorMessage = "Select Product")]
    public string OwnerId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter standard qty")]
    [Range(typeof(decimal), "0", RecipeRules.QtyMaxText, ErrorMessage = "Standard quantity must be from 0 to 100,000.")]
    public decimal? StandardQty { get; set; }

    [Range(typeof(decimal), "0", RecipeRules.CostMaxText, ErrorMessage = "Other cost must be from 0 to 10,000,000.")]
    public decimal? OtherCost { get; set; }

    [Range(typeof(decimal), "0", RecipeRules.PercentMaxText, ErrorMessage = "Other cost percent must be from 0 to 100,000.")]
    public decimal? OtherCostPercent { get; set; }

    [Required(ErrorMessage = "No data for save")]
    [MaxLength(RecipeRules.LinesMax, ErrorMessage = "A recipe can have at most 200 raw materials.")]
    public List<SaveRecipeLineRequest> Lines { get; set; } = new();
}

/// <summary>Limits the API and the page share (the page repeats them in recipe.component.ts).</summary>
public static class RecipeRules
{
    /// <summary>Items.Item_id nvarchar(20) is the longest owner id (OptionsID 4, AddonsID 5).</summary>
    public const int OwnerIdMax = 20;

    /// <summary>Recipe and standard quantities (money; the largest stored today is 9,000).</summary>
    public const decimal QtyMax = 100_000m;
    public const string QtyMaxText = "100000";

    public const decimal CostMax = 10_000_000m;
    public const string CostMaxText = "10000000";

    /// <summary>Other cost as a percent of the raw material cost can pass 100.</summary>
    public const decimal PercentMax = 100_000m;
    public const string PercentMaxText = "100000";

    /// <summary>The most lines one recipe has today is far below this.</summary>
    public const int LinesMax = 200;

    /// <summary>The recipe columns are money: 4 decimals.</summary>
    public const int Decimals = 4;
}

public enum RecipeSaveStatus
{
    Saved = 0,
    OwnerNotFound = 2,
    RawMaterialNotFound = 3
}

/// <summary>Filters and paging for Recipe Report (legacy R029); ALL is the legacy unfiltered value.</summary>
public class RecipeReportRequest : ReportPaging
{
    public const string All = "ALL";

    public string? CategoryId { get; set; }
    public string? ItemId { get; set; }
}

/// <summary>One raw-material line in the legacy ItemRecipe report.</summary>
public class RecipeReportRow
{
    public string ItemId { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public decimal StandardQty { get; set; }
    public string ElementCode { get; set; } = string.Empty;
    public string ElementName { get; set; } = string.Empty;
    public decimal RecipeQty { get; set; }
    public string UnitName { get; set; } = string.Empty;
    public string ElementType { get; set; } = string.Empty;
    public decimal CPU { get; set; }
    public decimal Cost { get; set; }
    public decimal SalesPercent { get; set; }
    public decimal OtherPercent { get; set; }
}
