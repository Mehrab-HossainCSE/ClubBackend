using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackOffice;

// ---------- Items Options (legacy frmItemsOptionsSetup "Items Options Setup", table ItemsOptions) ----------
// An item's option groups: each group (GroupName "668OG1") lists the options the sales screen offers for the item,
// with how many the waiter must / may choose (MinOption 1 = at least one, MaxOption = the most).

/// <summary>Limits the API and the page share (the page repeats them in items-options.component.ts).</summary>
public static class ItemsOptionsRules
{
    /// <summary>ItemsOptions.GroupName nvarchar(10).</summary>
    public const int GroupNameMax = 10;

    /// <summary>ItemsOptions.OptionsID nvarchar(4).</summary>
    public const int OptionIdMax = 4;

    /// <summary>ItemsOptions.Item_id nvarchar(20).</summary>
    public const int ItemIdMax = 20;

    /// <summary>The sales screen only knows "at least one" (1) or "optional" (0).</summary>
    public const int MinOptionMax = 1;

    /// <summary>Highest maximum (the live data uses 1000 for "no limit").</summary>
    public const int MaxOptionMax = 1000;

    /// <summary>Most options in one group (the largest live group has 55).</summary>
    public const int OptionsPerGroupMax = 500;
}

/// <summary>An item an option group can be set for.</summary>
public class ItemsOptionsItemDto
{
    /// <summary>Items.Item_id.</summary>
    public string ItemId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
    public bool IsActive { get; set; }

    /// <summary>Items.IsOptionsAvailable = 'Y'.</summary>
    public bool IsOptionsAvailable { get; set; }
}

/// <summary>An option to pick, as legacy's grid showed it.</summary>
public class ItemsOptionsOptionDto
{
    /// <summary>Options.OptionsID ("O001").</summary>
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string KitchenName { get; set; } = string.Empty;
}

public class ItemsOptionsSetupResponse
{
    public List<ItemCategoryOptionDto> Categories { get; set; } = new();

    /// <summary>Every item (legacy listed the selected category's items), by name.</summary>
    public List<ItemsOptionsItemDto> Items { get; set; } = new();

    /// <summary>Every option, by name.</summary>
    public List<ItemsOptionsOptionDto> Options { get; set; } = new();

    /// <summary>UsersSM.isDeletePermission = 'Y' (legacy shows Delete only then).</summary>
    public bool CanDelete { get; set; }
}

/// <summary>One option group of an item.</summary>
public class ItemOptionGroupDto
{
    public string GroupName { get; set; } = string.Empty;
    public int MinOption { get; set; }
    public int MaxOption { get; set; }

    /// <summary>The options in the group, in the order they were added.</summary>
    public List<string> OptionIds { get; set; } = new();
}

public class ItemOptionGroupsResponse
{
    public string ItemId { get; set; } = string.Empty;

    /// <summary>By group name.</summary>
    public List<ItemOptionGroupDto> Groups { get; set; } = new();

    /// <summary>The name the next new group will get ("668OG2").</summary>
    public string NextGroupName { get; set; } = string.Empty;
}

/// <summary>No GroupName adds a new group to the item; a GroupName replaces that group's options and limits.</summary>
public class SaveItemOptionGroupRequest
{
    [Required(ErrorMessage = "Select Item Name")]
    [MaxLength(ItemsOptionsRules.ItemIdMax, ErrorMessage = "Select Item Name")]
    public string ItemId { get; set; } = string.Empty;

    [MaxLength(ItemsOptionsRules.GroupNameMax, ErrorMessage = "Choose the option group again.")]
    public string? GroupName { get; set; }

    [Required(ErrorMessage = "Enter the minimum (0 or 1).")]
    [Range(0, ItemsOptionsRules.MinOptionMax, ErrorMessage = "Minimum must be 0 (optional) or 1 (at least one).")]
    public int? MinOption { get; set; }

    [Required(ErrorMessage = "Enter the maximum.")]
    [Range(0, ItemsOptionsRules.MaxOptionMax, ErrorMessage = "Maximum must be from 0 to 1000.")]
    public int? MaxOption { get; set; }

    [Required(ErrorMessage = "No Options Selected")]
    [MaxLength(ItemsOptionsRules.OptionsPerGroupMax, ErrorMessage = "A group can hold at most 500 options.")]
    public List<string> OptionIds { get; set; } = new();
}

public class DeleteItemOptionGroupRequest
{
    [Required(ErrorMessage = "No data for delete")]
    [MaxLength(ItemsOptionsRules.ItemIdMax, ErrorMessage = "No data for delete")]
    public string ItemId { get; set; } = string.Empty;

    [Required(ErrorMessage = "No data for delete")]
    [MaxLength(ItemsOptionsRules.GroupNameMax, ErrorMessage = "No data for delete")]
    public string GroupName { get; set; } = string.Empty;
}

public enum ItemOptionGroupSaveStatus
{
    Saved = 0,
    ItemNotFound = 1,
    GroupNotFound = 2,
    OptionNotFound = 3,
    NoGroupName = 4,
}
