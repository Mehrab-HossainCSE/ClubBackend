namespace ClubManagement.Models.BackOffice;

// ---------- Item Setup > Excel upload (legacy frmExcelDataUpload "Excel Data Upload") ----------
// One workbook with up to six sheets (Category, Kitchen, Item, Addons, OptionList, ItemsOptions); each sheet is
// uploaded on its own, and only adds new records: a row whose id or name is already in the database is refused.

/// <summary>The sheets, in the order they depend on each other.</summary>
public enum ItemExcelSheet
{
    Category,
    Kitchen,
    Options,
    Addons,
    Item,
    ItemsOptions,
}

/// <summary>A sheet's name in the workbook and its columns, as legacy read them (by header name).</summary>
public sealed record ItemExcelSheetDefinition(ItemExcelSheet Sheet, string SheetName, string Title, string[] Columns);

/// <summary>Rules the API and the page share (the page repeats the limits in item-excel-upload.component.ts).</summary>
public static class ItemExcelRules
{
    public const int MaxRows = 5000;
    public const long MaxFileBytes = 5 * 1024 * 1024;

    /// <summary>Highest price, HH price and shot value (as Item, Option and Addons setup).</summary>
    public const decimal AmountMax = 10_000_000m;

    /// <summary>Highest option minimum and maximum (as Items Options).</summary>
    public const int MinOptionMax = ItemsOptionsRules.MinOptionMax;
    public const int MaxOptionMax = ItemsOptionsRules.MaxOptionMax;

    /// <summary>Legacy's sheet names ("Category$"...) and column names, which a sheet must keep.</summary>
    public static readonly IReadOnlyList<ItemExcelSheetDefinition> Sheets = new List<ItemExcelSheetDefinition>
    {
        new(ItemExcelSheet.Category, "Category", "Category", new[] { "Category_Id", "Category_Name" }),
        new(ItemExcelSheet.Kitchen, "Kitchen", "Kitchen", new[] { "ID", "KitchenName" }),
        new(ItemExcelSheet.Options, "OptionList", "Options", new[] { "OptionsID", "Options_Name", "Price", "HHPrice", "Kitchen_ID", "ShotValue" }),
        new(ItemExcelSheet.Addons, "Addons", "Addons", new[] { "Addons_Id", "Addons_Name", "Addons_Price" }),
        new(ItemExcelSheet.Item, "Item", "Items", new[]
        {
            "Item_id", "Item_CategoryId", "Item_name", "Item_Price", "Item_HHPrice", "KitchenID",
            "HHAplicable", "OptionsAplicable", "Option_Price_Applicable",
        }),
        new(ItemExcelSheet.ItemsOptions, "ItemsOptions", "Items Options", new[] { "ItemID", "Item_Option_Group", "OptionsID", "Min_Option", "Max_Option" }),
    };

    public static ItemExcelSheetDefinition Definition(ItemExcelSheet sheet) => Sheets.First(s => s.Sheet == sheet);
}

/// <summary>One sheet of the chosen workbook, checked against the database.</summary>
public class ItemExcelSheetDto
{
    /// <summary>The ItemExcelSheet name ("Category"), sent back to upload the sheet.</summary>
    public string Sheet { get; set; } = string.Empty;

    /// <summary>The sheet's name in the workbook ("OptionList").</summary>
    public string SheetName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public bool Found { get; set; }

    /// <summary>Why the whole sheet can't be read (a missing column...); empty when it can.</summary>
    public string Problem { get; set; } = string.Empty;
    public List<string> Columns { get; set; } = new();
    public List<ItemExcelRowDto> Rows { get; set; } = new();
}

public class ItemExcelRowDto
{
    /// <summary>The row number in the sheet (the header is row 1).</summary>
    public int RowNumber { get; set; }

    /// <summary>The cells, in Columns order, as text.</summary>
    public List<string> Values { get; set; } = new();

    /// <summary>Why the row can't be uploaded; empty when it can.</summary>
    public string Problem { get; set; } = string.Empty;
}

public class ItemExcelReadResponse
{
    /// <summary>Every sheet the upload knows, found in the workbook or not, in ItemExcelSheet order.</summary>
    public List<ItemExcelSheetDto> Sheets { get; set; } = new();
}

public class ItemExcelUploadResultDto
{
    public string Sheet { get; set; } = string.Empty;
    public int RowsSaved { get; set; }
}

/// <summary>What is already in the database, for the checks.</summary>
public class ItemExcelContext
{
    public HashSet<string> CategoryIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> CategoryNames { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<int> KitchenIds { get; set; } = new();
    public HashSet<string> KitchenNames { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Item_id → Item_CategoryId.</summary>
    public Dictionary<string, string> ItemCategories { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> ItemNames { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> AddonIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> AddonNames { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> OptionIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> OptionNames { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> OptionGroups { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

// Checked rows ready to insert.

public sealed record ExcelCategoryLine(string Id, string Name);
public sealed record ExcelKitchenLine(int Id, string Name);
public sealed record ExcelOptionLine(string Id, string Name, decimal Price, decimal HhPrice, int KitchenId, decimal ShotValue);
public sealed record ExcelAddonLine(string Id, string Name, decimal Price);
public sealed record ExcelItemLine(string ItemId, string CategoryId, string Name, decimal Price, decimal HhPrice, int KitchenId,
                                   string HhApplicable, string OptionsAvailable, string OptionsPrice);
public sealed record ExcelItemOptionLine(string ItemId, string GroupName, string OptionId, int MinOption, int MaxOption);
