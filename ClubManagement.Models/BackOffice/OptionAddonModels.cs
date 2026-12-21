using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackOffice;

// ---------- Option (legacy frmOptionsManagement, table Options) and Addons (legacy frmAddonsSetup, table AddonsSetup) ----------

/// <summary>Which of the two pages: they share the API shape, the service and the Angular page.</summary>
public enum OptionAddonKind
{
    Option = 0,
    Addon = 1
}

/// <summary>
/// An option or an add-on. Name 2, HH price and shot value exist for options only (Options.OptionsNameInvoice,
/// HHPrice, ShotValue); for add-ons they are empty / 0.
/// </summary>
public class OptionAddonDto
{
    /// <summary>OptionsID ("O001") or AddonsID ("A0001").</summary>
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NameInvoice { get; set; } = string.Empty;

    /// <summary>Options.RegularPrice or AddonsSetup.AddonsPrice.</summary>
    public decimal Price { get; set; }
    public decimal HhPrice { get; set; }
    public decimal ShotValue { get; set; }
    public int? KitchenId { get; set; }
    public string KitchenName { get; set; } = string.Empty;
    public decimal VatPercent { get; set; }
    public decimal SdPercent { get; set; }
    public decimal ProfitPercent { get; set; }
    public bool IsInventory { get; set; }
}

public class OptionAddonsResponse
{
    /// <summary>By name, as legacy's lists.</summary>
    public List<OptionAddonDto> Rows { get; set; } = new();

    /// <summary>Departments, shown as "Kitchen" on the legacy forms.</summary>
    public List<SetupOptionDto> Kitchens { get; set; } = new();

    /// <summary>UsersSM.isDeletePermission = 'Y' (legacy shows Delete only then).</summary>
    public bool CanDelete { get; set; }
}

/// <summary>
/// No Id adds; an Id updates. Empty HH price, shot value, VAT, SD and profit save as 0.
/// NameInvoice, HhPrice and ShotValue are only read for options.
/// </summary>
public class SaveOptionAddonRequest
{
    [MaxLength(OptionAddonRules.IdMax, ErrorMessage = "This record was not found. Reload the page and try again.")]
    public string? Id { get; set; }

    [Required(ErrorMessage = "Name is required")]
    [MaxLength(OptionAddonRules.AddonNameMax, ErrorMessage = "Name can be at most 350 characters.")]
    public string Name { get; set; } = string.Empty;

    [MaxLength(OptionAddonRules.OptionNameMax, ErrorMessage = "Name 2 can be at most 250 characters.")]
    public string? NameInvoice { get; set; }

    [Required(ErrorMessage = "Kitchen is required")]
    [Range(1, int.MaxValue, ErrorMessage = "Kitchen is required")]
    public int? KitchenId { get; set; }

    [Required(ErrorMessage = "Price is required")]
    [Range(typeof(decimal), "0", OptionAddonRules.PriceMaxText, ErrorMessage = "Price must be from 0 to 10,000,000.")]
    public decimal? Price { get; set; }

    [Range(typeof(decimal), "0", OptionAddonRules.PriceMaxText, ErrorMessage = "HH price must be from 0 to 10,000,000.")]
    public decimal? HhPrice { get; set; }

    [Range(typeof(decimal), "0", OptionAddonRules.ShotValueMaxText, ErrorMessage = "Shot value must be from 0 to 10,000.")]
    public decimal? ShotValue { get; set; }

    [Range(typeof(decimal), "0", "100", ErrorMessage = "VAT must be from 0 to 100.")]
    public decimal? VatPercent { get; set; }

    [Range(typeof(decimal), "0", "100", ErrorMessage = "SD must be from 0 to 100.")]
    public decimal? SdPercent { get; set; }

    [Range(typeof(decimal), "0", OptionAddonRules.ProfitMaxText, ErrorMessage = "Profit percent must be from 0 to 1,000.")]
    public decimal? ProfitPercent { get; set; }

    public bool IsInventory { get; set; }
}

public class DeleteOptionAddonRequest
{
    [Required(ErrorMessage = "No data for delete")]
    [MaxLength(OptionAddonRules.IdMax, ErrorMessage = "No data for delete")]
    public string Id { get; set; } = string.Empty;
}

/// <summary>Limits the API and the page share (the page repeats them in option-addon.component.ts).</summary>
public static class OptionAddonRules
{
    /// <summary>Options.OptionsID nvarchar(4), AddonsSetup.AddonsID nvarchar(5).</summary>
    public const int IdMax = 5;

    /// <summary>Options.OptionsName and OptionsNameInvoice nvarchar(250).</summary>
    public const int OptionNameMax = 250;

    /// <summary>AddonsSetup.AddonsName nvarchar(350).</summary>
    public const int AddonNameMax = 350;

    /// <summary>Same as Item (decimal(18,2); the largest option price stored today is 60,000).</summary>
    public const decimal PriceMax = 10_000_000m;
    public const string PriceMaxText = "10000000";

    /// <summary>Every live option has shot value 0; decimal(18,2).</summary>
    public const decimal ShotValueMax = 10_000m;
    public const string ShotValueMaxText = "10000";

    /// <summary>Same as Item (the largest stored today is 36).</summary>
    public const decimal ProfitMax = 1_000m;
    public const string ProfitMaxText = "1000";

    public const int Decimals = 2;
}

public enum OptionAddonSaveStatus
{
    Saved = 0,
    NameExists = 1,
    NotFound = 2,
    KitchenNotFound = 3,
    NoFreeCode = 4
}
