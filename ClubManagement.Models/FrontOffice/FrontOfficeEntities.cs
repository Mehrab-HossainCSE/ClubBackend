namespace ClubManagement.Models.FrontOffice;

// Rows read from the legacy CCCL_DB tables. Column names follow the database.

public class WaiterRow
{
    public string WaiterID { get; set; } = string.Empty;
    public string WaiterName { get; set; } = string.Empty;
    public string? IsActive { get; set; }
    public string? IsVoidPermission { get; set; }
    public string? IsReprintPermission { get; set; }
}

public class TableRow
{
    public decimal TableID { get; set; }
    public decimal TableAreaID { get; set; }
    public string? TableName { get; set; }
    public int? NoOfChair { get; set; }
    public int? Booked { get; set; }
    public int? Free { get; set; }
}

public class ChairRow
{
    public decimal ChairId { get; set; }
    public decimal TableId { get; set; }
    public string? ChairName { get; set; }
    public bool IsBooked { get; set; }
}

public class MemberRow
{
    public string PrvCusID { get; set; } = string.Empty;
    public string? CusCategory { get; set; }
    public string? CusName { get; set; }
    public string CardNo { get; set; } = string.Empty;
    public string? MembershipNo { get; set; }
    public string? PinNo { get; set; }
    public decimal? CreditLimit { get; set; }
    public bool HasPhoto { get; set; }
}

public class ItemRow
{
    public string Item_id { get; set; } = string.Empty;
    public string Item_CategoryId { get; set; } = string.Empty;
    public string Item_name { get; set; } = string.Empty;
    public decimal? Item_RegularPrice { get; set; }
    public decimal? Item_HHPrice { get; set; }
    public decimal? CPU { get; set; }
    public string? Department { get; set; }
    public string? IsOptionsAvailable { get; set; }
    public string? IsInventory { get; set; }
    public string? IsOptionsPrice { get; set; }
    public string? HHApplicable { get; set; }
    public string? IsActive { get; set; }
    public decimal? VatPercent { get; set; }
    public decimal? SDPercent { get; set; }
    public string? isPreProductionItem { get; set; }
    public bool HasImage { get; set; }
}

public class OptionGroupRow
{
    public string Item_id { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public int MinOption { get; set; }
    public int MaxOption { get; set; }
}

public class ItemOptionRow
{
    public string Item_id { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public string OptionsID { get; set; } = string.Empty;
}

public class OptionRow
{
    public string OptionsID { get; set; } = string.Empty;
    public string? OptionsName { get; set; }
    public decimal? RegularPrice { get; set; }
    public decimal? HHPrice { get; set; }
    public int? KitchenID { get; set; }
    public bool? IsInventory { get; set; }
    public decimal? Vat { get; set; }
    public decimal? SD { get; set; }
}

public class AddonRow
{
    public string AddonsID { get; set; } = string.Empty;
    public string? AddonsName { get; set; }
    public decimal? AddonsPrice { get; set; }
    public bool? IsInventory { get; set; }
    public decimal? Vat { get; set; }
    public decimal? SD { get; set; }
}

public class SoftwareConfigRow
{
    public string? IsHHEnable { get; set; }
    public DateTime? HH_Start { get; set; }
    public DateTime? HH_End { get; set; }
    public bool? IsRawMaterialExpire { get; set; }
}

/// <summary>A recipe line with its cost per recipe unit (legacy *RecipeRepository.baseSelctionQuery).</summary>
public class RecipeRow
{
    public decimal? StandardQty { get; set; }
    public int RawMaterialID { get; set; }
    public decimal? RecipeQty { get; set; }
    public decimal? ReceipeCPU { get; set; }
    public string? Department { get; set; }
}

/// <summary>Kitchen stock by expire date (SP_GetRawMatStocksByExpireDateKitchen).</summary>
public class KitchenStockRow
{
    public int ID { get; set; }
    public decimal vBalQty { get; set; }
    public DateTime vExpireDate { get; set; }
}

public class PrepProductionRow
{
    public decimal ID { get; set; }
    public decimal? ItemQty { get; set; }
}

public class SaleLineRow
{
    public string Invoice { get; set; } = string.Empty;
    public DateTime? SaleDT { get; set; }
    public string? Item_id { get; set; }
    public int? ItemSL { get; set; }
    public string? OptionsID { get; set; }
    public string? AddonsID { get; set; }
    public string? ItemName { get; set; }
    public decimal? RPU { get; set; }
    public decimal? SQty { get; set; }
    public decimal? rQty { get; set; }
    public decimal? ServiceCharge { get; set; }
    public decimal? ScAmt { get; set; }
    public string? CounterID { get; set; }
    public string? PrvCusID { get; set; }
    public string? UserId { get; set; }
    public bool? isMemberPaid { get; set; }
}

/// <summary>
/// One order row, the in-memory equivalent of a legacy TempSales row
/// (item, option or addon line). Built by the server from the request.
/// </summary>
public class OrderRow
{
    public int Seq { get; set; }
    public string ItemId { get; set; } = string.Empty;
    public int ItemSl { get; set; }
    public string OptionsId { get; set; } = string.Empty;
    public string AddonsId { get; set; } = string.Empty;
    public string OptionsGroupName { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public decimal Rpu { get; set; }
    public decimal Vat { get; set; }
    public decimal Sd { get; set; }
    public decimal ServiceChargePercent { get; set; }
    public decimal Qty { get; set; }
    public decimal Cpu { get; set; }
    public string IsHappyHourPrice { get; set; } = "N";
    /// <summary>Trimmed Items.Item_CategoryId of the line's item; null when the item is not in Items (open item).</summary>
    public string? CategoryId { get; set; }
    /// <summary>Items.Department of the line's item (legacy reads it through the Items join).</summary>
    public int Department { get; set; }
    public string Instruction { get; set; } = string.Empty;
    public string InstructionIds { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string? ChairId { get; set; }

    public bool IsItemLine => OptionsId.Length == 0 && AddonsId.Length == 0;
    public bool IsOptionLine => OptionsId.Length > 0;
}

// ---------- Rows written by the order save (legacy SaleRepositories.Save) ----------

public class SaleSummaryWrite
{
    public string Invoice { get; set; } = string.Empty;
    public string OrderNo { get; set; } = string.Empty;
    public DateTime SaleDT { get; set; }
    public decimal TotalCost { get; set; }
    public decimal TotalAmt { get; set; }
    public decimal VAT { get; set; }
    public decimal ScAmt { get; set; }
    public decimal ServiceCharge { get; set; }
    public decimal NetAmt { get; set; }
    public string ShopID { get; set; } = "S01";
    public string CounterID { get; set; } = string.Empty;
    public string PrvCusID { get; set; } = string.Empty;
    public string TblNo { get; set; } = string.Empty;
    public string Waiter { get; set; } = string.Empty;
    public string KOT { get; set; } = string.Empty;
    public decimal PaidAmt { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string WaiterID { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
    public decimal PrvBalance { get; set; }
    public decimal NewBalance { get; set; }
    public string ChairId { get; set; } = string.Empty;
    public int ServiceChargeId { get; set; }
}

public class SaleLineWrite
{
    public string Invoice { get; set; } = string.Empty;
    public string OrderNo { get; set; } = string.Empty;
    public DateTime SaleDT { get; set; }
    public string ItemId { get; set; } = string.Empty;
    public int ItemSL { get; set; }
    public string OptionsID { get; set; } = string.Empty;
    public string OptionsGroupName { get; set; } = string.Empty;
    public string AddonsID { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public decimal CPU { get; set; }
    public decimal RPU { get; set; }
    public decimal SQty { get; set; }
    public string ShopID { get; set; } = "S01";
    public decimal TotalCost { get; set; }
    public decimal TotalAmt { get; set; }
    public string IsHappyHourPrice { get; set; } = "N";
    public decimal Sc { get; set; }
    public decimal ScAmt { get; set; }
    public decimal VAT { get; set; }
    public decimal NetAmt { get; set; }
    public string CounterID { get; set; } = string.Empty;
    public string PrvCusID { get; set; } = string.Empty;
    public decimal VATPrcnt { get; set; }
    public string TblNo { get; set; } = string.Empty;
    public string Waiter { get; set; } = string.Empty;
    public string KOT { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public decimal ServiceCharge { get; set; }
    public string Instruction { get; set; } = string.Empty;
    public string IsInvoicePrint { get; set; } = "Y";
    public string Area { get; set; } = string.Empty;
    public decimal PrvBalance { get; set; }
    public decimal NewBalance { get; set; }
    public string InstructionIDs { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public decimal ContinentalRPU { get; set; }
    public int Department { get; set; }
}

public class SaleRawMaterialWrite
{
    public string Invoice { get; set; } = string.Empty;
    public DateTime SaleDT { get; set; }
    public int RawMaterialId { get; set; }
    public decimal RawMaterialSQty { get; set; }
    public decimal RawMaterialCPU { get; set; }
    public string ItemId { get; set; } = string.Empty;
    public string OptionsID { get; set; } = string.Empty;
    public string AddonsID { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public DateTime ExpireDate { get; set; }
}

public class KitchenStockUpdate
{
    public int RawMaterialId { get; set; }
    public decimal Qty { get; set; }
    public DateTime ExpireDate { get; set; }
    public string ShopId { get; set; } = string.Empty;
}

public class PrepProductionUpdate
{
    public decimal Id { get; set; }
    /// <summary>Quantity to take; null means set ItemQty to 0 (legacy "use the whole batch").</summary>
    public decimal? Take { get; set; }
}

/// <summary>Everything one Send KOT writes, in the legacy order.</summary>
public class OrderWritePlan
{
    public SaleSummaryWrite Summary { get; set; } = new();
    public List<SaleLineWrite> Lines { get; set; } = new();
    public List<PrepProductionUpdate> PrepUpdates { get; set; } = new();
    public List<KitchenStockUpdate> StockUpdates { get; set; } = new();
    public List<SaleRawMaterialWrite> RawMaterials { get; set; } = new();
    public string OrderFrom { get; set; } = "Web";
    public DateTime Now { get; set; }
}

public class ItemLookupRow
{
    public string Item_id { get; set; } = string.Empty;
    public string? Item_name { get; set; }
    public string? IsInventory { get; set; }
    public string? isPreProductionItem { get; set; }
}

public class OptionLookupRow
{
    public string OptionsID { get; set; } = string.Empty;
    public string? OptionsName { get; set; }
    public bool? IsInventory { get; set; }
}

public class AddonLookupRow
{
    public string AddonsID { get; set; } = string.Empty;
    public string? AddonsName { get; set; }
    public bool? IsInventory { get; set; }
}

public class VoidLineWrite
{
    public string CounterId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string PrvCusID { get; set; } = string.Empty;
    public string ItemId { get; set; } = string.Empty;
    public int ItemSL { get; set; }
    public string OptionsID { get; set; } = string.Empty;
    public string AddonsID { get; set; } = string.Empty;
    public string Invoice { get; set; } = string.Empty;
    public int VQty { get; set; }
}
