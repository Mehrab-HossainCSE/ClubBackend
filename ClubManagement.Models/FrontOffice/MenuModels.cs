namespace ClubManagement.Models.FrontOffice;

/// <summary>Everything the sales screen needs to build the menu and price the cart without further calls.</summary>
public class MenuResponse
{
    public List<MenuCategory> Categories { get; set; } = new();
    public List<MenuItem> Items { get; set; } = new();
    public List<MenuOptionGroup> OptionGroups { get; set; } = new();
    public List<MenuOption> Options { get; set; } = new();
    public List<MenuAddon> Addons { get; set; } = new();
    public List<CookInstructionDto> Instructions { get; set; } = new();
    public List<KitchenDto> Kitchens { get; set; } = new();
    /// <summary>Happy-hour window as time of day, "HH:mm:ss".</summary>
    public string HappyHourStart { get; set; } = "00:00:00";
    public string HappyHourEnd { get; set; } = "00:00:00";
    /// <summary>Category whose item lines are free (legacy GlobalData.ComplementartyCategoryId).</summary>
    public string ComplimentaryCategoryId { get; set; } = string.Empty;
    /// <summary>Service charge % of the chosen service type.</summary>
    public decimal ServiceChargePercent { get; set; }
    /// <summary>GlobalSetup.ServiceCharge %, used only by the daily-limit check.</summary>
    public decimal GlobalServiceChargePercent { get; set; }
    public DateTime ServerTime { get; set; }
}

public class MenuCategory
{
    public string CategoryId { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public bool HasImage { get; set; }
}

public class MenuItem
{
    public string ItemId { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public decimal RegularPrice { get; set; }
    public decimal HappyHourPrice { get; set; }
    public bool HappyHourApplicable { get; set; }
    /// <summary>The item itself is free; its options carry the price.</summary>
    public bool OptionsPriced { get; set; }
    public bool HasOptions { get; set; }
    public decimal VatPercent { get; set; }
    public decimal SdPercent { get; set; }
    public bool HasImage { get; set; }
}

public class MenuOptionGroup
{
    public string ItemId { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public int MinOption { get; set; }
    public int MaxOption { get; set; }
    public List<string> OptionIds { get; set; } = new();
}

public class MenuOption
{
    public string OptionsId { get; set; } = string.Empty;
    public string OptionsName { get; set; } = string.Empty;
    public decimal RegularPrice { get; set; }
    public decimal HappyHourPrice { get; set; }
    public decimal Vat { get; set; }
    public decimal Sd { get; set; }
}

public class MenuAddon
{
    public string AddonsId { get; set; } = string.Empty;
    public string AddonsName { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal Vat { get; set; }
    public decimal Sd { get; set; }
}

public class CookInstructionDto
{
    public decimal Id { get; set; }
    public string Instruction { get; set; } = string.Empty;
}
