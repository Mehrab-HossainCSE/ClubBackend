using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackOffice;

// ---------- Raw Material Setup > Excel Upload (legacy frmRawMaterialExcelDataUpload) ----------
// Loads opening stock from a sheet: "Warehouse upload" receives every row into the store as one receiving challan;
// "Kitchen upload" then issues the kitchen rows (ShopId = a kitchen's id) from the store to those kitchens.

/// <summary>Rules the API and the page share (the page repeats the limits in raw-material-excel-upload.component.ts).</summary>
public static class RawMaterialExcelRules
{
    /// <summary>The store's shop id: rows with it stay in the store; any other id is a kitchen (Department.ID).</summary>
    public const string StoreShopId = "9999";

    /// <summary>The expiry date of every lot while SoftwareConfiguration.IsRawMaterialExpire is off (legacy GlobalExpireDate).</summary>
    public static readonly DateTime NoExpiryDate = new(3000, 1, 1);

    public const int MaxRows = 5000;
    public const long MaxFileBytes = 5 * 1024 * 1024;

    /// <summary>Highest quantity and CPU in a row.</summary>
    public const decimal AmountMax = 10_000_000m;

    /// <summary>Legacy sheet columns, in order. An old sheet keeps working; columns 7-11 are not read (see ExcelStockRow).</summary>
    public static readonly string[] Columns =
    {
        "ExpireDate", "ShopId", "RawMeterialId", "RawMaterialName", "CPU", "BAL_QTY",
        "UnitId", "UpdatedBy", "UpdatedDate", "SupId", "ConversionRate",
    };

    public const string SheetName = "RawMaterialStockSheet";
}

/// <summary>What the page needs before a sheet is chosen.</summary>
public class RawMaterialExcelInfoDto
{
    /// <summary>SoftwareConfiguration.IsRawMaterialExpire: when off, every lot gets 3000-01-01 and the sheet's dates are not read.</summary>
    public bool TracksExpiry { get; set; }

    /// <summary>Suppliers for the warehouse challan (legacy took the first row's SupId).</summary>
    public List<SetupOptionDto> Suppliers { get; set; } = new();

    /// <summary>yyyy-MM-dd of the last warehouse / kitchen Excel upload; empty when there was none.</summary>
    public string LastWarehouseUpload { get; set; } = string.Empty;
    public string LastKitchenUpload { get; set; } = string.Empty;
}

/// <summary>One sheet row as the page shows it, checked against the database.</summary>
public class ExcelStockRowDto
{
    /// <summary>The row number in the sheet (the header is row 1).</summary>
    public int RowNumber { get; set; }

    /// <summary>yyyy-MM-dd; empty when the sheet's date can't be read.</summary>
    public string ExpireDate { get; set; } = string.Empty;
    public string ShopId { get; set; } = string.Empty;

    /// <summary>"Store" or the kitchen's name.</summary>
    public string ShopName { get; set; } = string.Empty;
    public bool IsKitchen { get; set; }
    public int RawMaterialId { get; set; }

    /// <summary>The raw material's name in the database (the sheet's name column is not used).</summary>
    public string RawMaterialName { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public string RecipeUnitName { get; set; } = string.Empty;
    public decimal? Cpu { get; set; }

    /// <summary>BAL_QTY: in the raw material's unit.</summary>
    public decimal? Qty { get; set; }

    /// <summary>The raw material's conversion rate in the database (the sheet's column is not used).</summary>
    public decimal ConversionRate { get; set; }

    /// <summary>Qty x conversion rate: what goes into stock, in recipe units.</summary>
    public decimal StockQty { get; set; }

    /// <summary>Why the row can't be posted; empty when it can.</summary>
    public string Problem { get; set; } = string.Empty;
}

public class ExcelReadResponse
{
    public List<ExcelStockRowDto> Rows { get; set; } = new();
}

/// <summary>A row sent back to be posted; the API checks it again.</summary>
public class ExcelStockRowRequest
{
    public int RowNumber { get; set; }

    /// <summary>yyyy-MM-dd; not read while expiry is off.</summary>
    [MaxLength(10)]
    public string? ExpireDate { get; set; }

    [MaxLength(20)]
    public string? ShopId { get; set; }

    public int RawMaterialId { get; set; }
    public decimal? Cpu { get; set; }
    public decimal? Qty { get; set; }
}

public class PostWarehouseUploadRequest
{
    [Required(ErrorMessage = "Choose the supplier.")]
    [Range(1, int.MaxValue, ErrorMessage = "Choose the supplier.")]
    public int? SupplierId { get; set; }

    [Required(ErrorMessage = "Nothing to upload.")]
    [MaxLength(RawMaterialExcelRules.MaxRows, ErrorMessage = "A sheet can hold at most 5000 rows.")]
    public List<ExcelStockRowRequest> Rows { get; set; } = new();
}

public class PostKitchenUploadRequest
{
    [Required(ErrorMessage = "Nothing to upload.")]
    [MaxLength(RawMaterialExcelRules.MaxRows, ErrorMessage = "A sheet can hold at most 5000 rows.")]
    public List<ExcelStockRowRequest> Rows { get; set; } = new();
}

public class ExcelUploadResultDto
{
    /// <summary>Receiving challan (yyyy/MM/nnnn) or kitchen issue challan number.</summary>
    public string ChallanNo { get; set; } = string.Empty;
    public int RowsPosted { get; set; }

    /// <summary>Rows left out: quantity 0 (and, for the kitchen upload, store rows).</summary>
    public int RowsSkipped { get; set; }
}

/// <summary>A raw material as the upload needs it.</summary>
public class ExcelRawMaterialDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int UnitTypeId { get; set; }
    public string UnitName { get; set; } = string.Empty;
    public string RecipeUnitName { get; set; } = string.Empty;
    public decimal Cpu { get; set; }
    public decimal ConversionRate { get; set; }
}

/// <summary>A checked row ready to post.</summary>
public class ExcelStockLine
{
    public int RowNumber { get; set; }
    public DateTime ExpireDate { get; set; }
    public int? KitchenId { get; set; }
    public int RawMaterialId { get; set; }
    public string RawMaterialName { get; set; } = string.Empty;
    public int UnitId { get; set; }
    public string UnitName { get; set; } = string.Empty;
    public decimal Cpu { get; set; }
    public decimal Qty { get; set; }
    public decimal StockQty { get; set; }
}

/// <summary>A raw material the store can't issue enough of.</summary>
public record KitchenShortage(string RawMaterialName, decimal Needed, decimal Available);
