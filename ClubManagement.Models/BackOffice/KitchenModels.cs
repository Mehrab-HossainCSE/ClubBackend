using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackOffice;

// ---------- Kitchen Display (legacy KitchenDisplay/frmKitchenDisplay, tables KOTProcessing, KOTProcessingHistory, Sale) ----------

/// <summary>KOTProcessing.KOTStatus values the kitchen screen moves through (legacy frmKitchenDisplay.KotStatus).</summary>
public static class KotStatuses
{
    public const string New = "NEW";
    public const string Processing = "PROCESSING";
    public const string Complete = "COMPLETE";
    public const string Delivered = "DELIVERED";

    /// <summary>The status each button moves to: Start Processing, Process Complete, Serve.</summary>
    public static string? Next(string status) => status switch
    {
        New => Processing,
        Processing => Complete,
        Complete => Delivered,
        _ => null
    };
}

public class KitchenDisplayResponse
{
    /// <summary>The kitchen shown; null when the user has none and may not choose.</summary>
    public int? KitchenId { get; set; }
    public string KitchenName { get; set; } = string.Empty;
    /// <summary>Admins (and the development super user) may look at any kitchen; others see their own (UsersSM.KitchenId).</summary>
    public bool CanChooseKitchen { get; set; }
    public List<LookupDto> Kitchens { get; set; } = new();
    public List<KitchenOrderDto> Orders { get; set; } = new();
    /// <summary>Server time of this read, shown as "updated at".</summary>
    public DateTime LoadedAt { get; set; }
}

/// <summary>One KOT card.</summary>
public class KitchenOrderDto
{
    public string Kot { get; set; } = string.Empty;
    /// <summary>Last 4 digits of the KOT without leading zeros, as legacy shows it.</summary>
    public string KotNumber { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Invoice { get; set; } = string.Empty;
    public DateTime? SaleDate { get; set; }
    public DateTime? ServeDate { get; set; }
    public string Area { get; set; } = string.Empty;
    public string TableNo { get; set; } = string.Empty;
    public string MembershipNo { get; set; } = string.Empty;
    public string MemberName { get; set; } = string.Empty;
    public string ServiceName { get; set; } = string.Empty;
    public string OrderFrom { get; set; } = string.Empty;
    public List<KitchenOrderItemDto> Items { get; set; } = new();
}

public class KitchenOrderItemDto
{
    public string ItemName { get; set; } = string.Empty;
    /// <summary>Quantity still to make (sale qty less voided qty); 0 for an item whose options carry the quantity.</summary>
    public decimal Qty { get; set; }
    /// <summary>Fully voided: shown struck through.</summary>
    public bool IsVoided { get; set; }
    /// <summary>An option or add-on line under its item.</summary>
    public bool IsExtra { get; set; }
}

/// <summary>KOTProcessing row read for the screen.</summary>
public class KotRow
{
    public string Kot { get; set; } = string.Empty;
    public string? KotStatus { get; set; }
    public string? OrderFrom { get; set; }
    public DateTime? ServeDate { get; set; }
}

/// <summary>Sale line of a KOT that belongs to the kitchen.</summary>
public class KotLineRow
{
    public string Kot { get; set; } = string.Empty;
    public int SalesId { get; set; }
    public string? Invoice { get; set; }
    public string? ItemId { get; set; }
    public string? OptionsId { get; set; }
    public string? AddonsId { get; set; }
    public string? ItemName { get; set; }
    public decimal SQty { get; set; }
    public decimal RQty { get; set; }
    public string? IsOptionsAvailable { get; set; }
    public string? Area { get; set; }
    public string? TblNo { get; set; }
    public string? PrvCusId { get; set; }
}

public class KotHeaderRow
{
    public string Invoice { get; set; } = string.Empty;
    public DateTime? SaleDT { get; set; }
    public string? ServiceName { get; set; }
}

public class MemberNameRow
{
    public string PrvCusId { get; set; } = string.Empty;
    public string? MembershipNo { get; set; }
    public string? CusName { get; set; }
}

public class AdvanceKotRequest
{
    [Required(ErrorMessage = "Select an order.")]
    [MaxLength(50, ErrorMessage = "Select an order from the screen.")]
    public string Kot { get; set; } = string.Empty;

    /// <summary>The status the card showed, so a card moved meanwhile on another screen is not moved twice.</summary>
    [Required(ErrorMessage = "Reload the screen and try again.")]
    [MaxLength(50, ErrorMessage = "Reload the screen and try again.")]
    public string FromStatus { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "Select a kitchen from the list.")]
    public int? KitchenId { get; set; }
}

public enum KotAdvanceStatus
{
    Moved = 0,
    /// <summary>Not open in this kitchen any more, or already moved by someone else.</summary>
    Stale = 1
}

/// <summary>A sale line the kitchen may void (legacy SaleRepositories.SelectForVoidFromKitchen).</summary>
public class KitchenVoidLineRow
{
    public string Invoice { get; set; } = string.Empty;
    public string? ItemId { get; set; }
    public int ItemSl { get; set; }
    public string? OptionsId { get; set; }
    public string? AddonsId { get; set; }
    public string? ItemName { get; set; }
    public decimal SQty { get; set; }
    public decimal RQty { get; set; }
    public string? CounterId { get; set; }
    public string? UserId { get; set; }
    public string? PrvCusId { get; set; }
}

public class KitchenVoidLinesResponse
{
    public string Kot { get; set; } = string.Empty;
    public string Invoice { get; set; } = string.Empty;
    public List<KitchenVoidLineDto> Lines { get; set; } = new();
}

public class KitchenVoidLineDto
{
    public string ItemId { get; set; } = string.Empty;
    public int ItemSl { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public decimal Qty { get; set; }
    /// <summary>Item lines can be ticked; option and add-on lines follow their item.</summary>
    public bool IsExtra { get; set; }
}

public class KitchenVoidRequest
{
    [Required(ErrorMessage = "Select an order.")]
    [MaxLength(50, ErrorMessage = "Select an order from the screen.")]
    public string Kot { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "Select a kitchen from the list.")]
    public int? KitchenId { get; set; }

    /// <summary>Reject voids every item line of this kitchen; Modify voids the ticked ones.</summary>
    public bool IsReject { get; set; }

    public List<KitchenVoidLineKey> Lines { get; set; } = new();
}

public class KitchenVoidLineKey
{
    [Required(ErrorMessage = "No Item Selected for Void")]
    [MaxLength(20, ErrorMessage = "No Item Selected for Void")]
    public string ItemId { get; set; } = string.Empty;

    public int ItemSl { get; set; }
}

// ---------- Item Order Hold (legacy KitchenDisplay/frmItemOrderHold, Items.IsActive) ----------

public class ItemHoldDto
{
    public string ItemId { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    /// <summary>Items.IsActive = 'Y' (legacy "Active"); anything else is "Hold".</summary>
    public bool IsActive { get; set; }
}

public class SaveItemHoldRequest
{
    [Required(ErrorMessage = "There are no changes to save.")]
    [MinLength(1, ErrorMessage = "There are no changes to save.")]
    [MaxLength(2000, ErrorMessage = "Save fewer items at a time.")]
    public List<ItemHoldChange> Changes { get; set; } = new();
}

public class ItemHoldChange
{
    [Required(ErrorMessage = "Reload the page and try again.")]
    [MaxLength(20, ErrorMessage = "Reload the page and try again.")]
    public string ItemId { get; set; } = string.Empty;

    public bool IsActive { get; set; }
}
