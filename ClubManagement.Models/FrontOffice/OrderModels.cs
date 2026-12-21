using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.FrontOffice;

/// <summary>
/// The complete order the browser kept in local storage. Prices are NOT sent:
/// the server prices every line from the database.
/// </summary>
public class OrderRequest
{
    [Required] public decimal AreaId { get; set; }
    [Required] public int ServiceChargeId { get; set; }
    [Required] public decimal TableId { get; set; }
    public List<decimal> ChairIds { get; set; } = new();
    [Required(ErrorMessage = "Select a Member"), MaxLength(14)] public string PrvCusID { get; set; } = string.Empty;
    /// <summary>Counter ID configured on this device (desktop: counter.ini).</summary>
    [MaxLength(10)] public string CounterId { get; set; } = string.Empty;
    public List<OrderLineRequest> Lines { get; set; } = new();
}

public class SubmitOrderRequest : OrderRequest
{
    [Required(ErrorMessage = "Enter the member PIN."), MaxLength(50)] public string Pin { get; set; } = string.Empty;
    /// <summary>The "Invoice Print" checkbox of the PIN dialog.</summary>
    public bool PrintInvoice { get; set; }
}

/// <summary>One item as added to the order, with its options and addons.</summary>
public class OrderLineRequest
{
    [Required, MaxLength(20)] public string ItemId { get; set; } = string.Empty;
    [Range(1, 999, ErrorMessage = "Quantity must be between 1 and 999.")] public int Qty { get; set; } = 1;
    public List<OrderOptionRequest> Options { get; set; } = new();
    public List<OrderAddonRequest> Addons { get; set; } = new();
    public List<decimal> InstructionIds { get; set; } = new();
    [MaxLength(1000)] public string? InstructionText { get; set; }
    [RegularExpression(@"^\d{0,2}$", ErrorMessage = "Priority must be a number of up to 2 digits.")] public string? Priority { get; set; }
    /// <summary>
    /// The options were changed with Edit. The desktop then saves them with VAT and SD 0 and after the addons
    /// (defect D5, reproduced as agreed).
    /// </summary>
    public bool OptionsEdited { get; set; }
    /// <summary>Set only for an open item (ItemId "9999").</summary>
    public OpenItemRequest? OpenItem { get; set; }
}

public class OrderOptionRequest
{
    [Required, MaxLength(4)] public string OptionsId { get; set; } = string.Empty;
    [Required, MaxLength(10)] public string GroupName { get; set; } = string.Empty;
    [Range(1, 999)] public int Qty { get; set; } = 1;
}

public class OrderAddonRequest
{
    [Required, MaxLength(5)] public string AddonsId { get; set; } = string.Empty;
    [Range(1, 999)] public int Qty { get; set; } = 1;
}

public class OpenItemRequest
{
    [Required, MaxLength(200)] public string Name { get; set; } = string.Empty;
    [Range(0, 9999999)] public decimal Price { get; set; }
    [Range(0, 9999999)] public decimal Cpu { get; set; }
    [Range(0, 100)] public decimal ServiceChargePercent { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Please Select Kitchen")] public int Department { get; set; }
}

public class ValidateOrderResponse
{
    public bool CanSubmit { get; set; }
    /// <summary>The member has no attendance today; the waiter must confirm marking it.</summary>
    public bool NeedsAttendance { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class SubmitOrderResponse
{
    public string Invoice { get; set; } = string.Empty;
    public string OrderNo { get; set; } = string.Empty;
    public decimal NetAmount { get; set; }
}

public class AttendanceRequest
{
    [Required, MaxLength(14)] public string PrvCusID { get; set; } = string.Empty;
}

public class ReleaseChairRequest
{
    [Required] public decimal ChairId { get; set; }
}
