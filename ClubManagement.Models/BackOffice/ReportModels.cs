namespace ClubManagement.Models.BackOffice;

// ---------- Shared by every HTML report ----------

/// <summary>The report heading: CompanyInfo (Company Setup), with the logo uploaded there.</summary>
public class ReportCompanyDto
{
    public string CompanyName { get; set; } = string.Empty;
    public string CompanyAddress { get; set; } = string.Empty;
    public string VATRegNo { get; set; } = string.Empty;

    /// <summary>CompanyInfo.ImageUrl: a path on the API server such as /uploads/company/logo-20261220103000.png, or empty.</summary>
    public string LogoUrl { get; set; } = string.Empty;
}

/// <summary>What every report prints above its rows: the company, and when and by whom it was made.</summary>
public abstract class ReportHeader
{
    public ReportCompanyDto Company { get; set; } = new();
    public DateTime GeneratedAt { get; set; }
    public string GeneratedBy { get; set; } = string.Empty;
}

/// <summary>One report: the heading and its rows.</summary>
public class ReportResponse<T> : ReportHeader
{
    public List<T> Rows { get; set; } = new();
}

// ---------- Topup Report (legacy frmTopupReport, R006) ----------

public class TopupReportRequest
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string UserId { get; set; } = "ALL";
}

public class TopupReportUserDto
{
    public string UserId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

// ---------- Refund Report (legacy frmRefundReport, R007) ----------
public class RefundReportRow
{
    public decimal CustomerLedgerID { get; set; }
    public decimal Amount { get; set; }
    public string PrvCusID { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime? Dates { get; set; }
    public string UpdateBy { get; set; } = string.Empty;
    public string username { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;
    public string CardNo { get; set; } = string.Empty;
    public string MembershipNO { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string RefundId { get; set; } = string.Empty;
    public string PayType { get; set; } = string.Empty;
    public string BankCreditCardName { get; set; } = string.Empty;
    public string ChequeCardNo { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public string LogInName { get; set; } = string.Empty;
}

public class TopupReportDetailRow
{
    public decimal CustomerLedgerID { get; set; }
    public decimal Amount { get; set; }
    public DateTime? Dates { get; set; }
    public string UpdateBy { get; set; } = string.Empty;
    public string username { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;
    public string CardNo { get; set; } = string.Empty;
    public string MembershipNO { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string TOPUPID { get; set; } = string.Empty;
    public string PayType { get; set; } = string.Empty;
    public string BankCreditCardName { get; set; } = string.Empty;
    public string ChequeCardNo { get; set; } = string.Empty;
    public string LogInName { get; set; } = string.Empty;
}

public class TopupCashCardRow
{
    public decimal Amount { get; set; }
    public DateTime? Dates { get; set; }
    public string TOPUPID { get; set; } = string.Empty;
    public string PayType { get; set; } = string.Empty;
    public string BankCreditCardName { get; set; } = string.Empty;
    public string ChequeCardNo { get; set; } = string.Empty;
    public string userid { get; set; } = string.Empty;
    public string username { get; set; } = string.Empty;
}

public class TopupReportSummaryRow
{
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public int TopupCount { get; set; }
    public decimal TotalAmount { get; set; }
}

public class ReportOption
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class ReportMaterialOption
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int GroupId { get; set; }
}

/// <summary>Filter lists shared by the stock reports.</summary>
public class StockReportLookups
{
    /// <summary>RawMeterialGroup (legacy RawMeterialGroupRepository.SelectAll).</summary>
    public List<ReportOption> Groups { get; set; } = new();

    /// <summary>RawMeterial with its group (legacy loads them per group).</summary>
    public List<ReportMaterialOption> Materials { get; set; } = new();

    /// <summary>Department (kitchens), as legacy LoadKitchen; the page adds "All" and Warehouse (9999).</summary>
    public List<ReportOption> Kitchens { get; set; } = new();

    /// <summary>Suppliers that have received raw materials (legacy receive report's supplier list).</summary>
    public List<ReportOption> ReceiveSuppliers { get; set; } = new();
}

/// <summary>Filters and paging for Kitchen Issue Report (legacy R030).</summary>
public class KitchenIssueReportRequest : ReportPaging
{
    public const string All = "ALL";

    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int KitchenId { get; set; } = -1;
    public int GroupId { get; set; } = -1;
    public int RawMaterialId { get; set; } = -1;
    public string? ChallanNo { get; set; }
}

public class KitchenIssueChallansRequest
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int KitchenId { get; set; } = -1;
}

/// <summary>One issue/receipt/return line from sp_RawMaterialKitchenIssueRcv_rpt.</summary>
public class KitchenIssueReportRow
{
    public int KitchenId { get; set; }
    public string ChallanNo { get; set; } = string.Empty;
    public string Ref { get; set; } = string.Empty;
    public string IssueNote { get; set; } = string.Empty;
    public DateTime? IssueDate { get; set; }
    public int RawMaterialId { get; set; }
    public string RawMaterialName { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public decimal CPU { get; set; }
    public DateTime? ExpireDate { get; set; }
    public string EntryBy { get; set; } = string.Empty;
    public DateTime? EntryDate { get; set; }
    public decimal IssueQty { get; set; }
    public bool IsReceived { get; set; }
    public string ReceivedBy { get; set; } = string.Empty;
    public DateTime? ReceivedDate { get; set; }
    public decimal ReceivedQty { get; set; }
    public string ReceivedNote { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public decimal RtnQty { get; set; }
    public DateTime? RtnDate { get; set; }
    public string RtnNote { get; set; } = string.Empty;
}

// ---------- Raw Material Stock Report (legacy FrmRawMaterialStockReport, R001) ----------

/// <summary>Legacy check boxes: none = every lot, "Without Zero" = balance above 0, "Negative Stock" = balance 0 or below.</summary>
public enum StockBalanceFilter
{
    All = 0,
    WithoutZero = 1,
    NegativeOrZero = 2
}

public class RawMaterialStockReportRequest
{
    /// <summary>-1 = all groups.</summary>
    public int GroupId { get; set; } = -1;

    /// <summary>-1 = all raw materials.</summary>
    public int RawMaterialId { get; set; } = -1;

    /// <summary>-1 = warehouse and every kitchen, 9999 = warehouse, else Department.ID.</summary>
    public int LocationId { get; set; } = -1;

    public StockBalanceFilter Balance { get; set; } = StockBalanceFilter.All;
}

/// <summary>
/// One stock lot, as sp_getStockReport / sp_getStockReportOnlyZero return it: quantities are divided by the
/// raw material's conversion rate (purchase units), BalanceValue = balance x CPU.
/// For the warehouse, SalesQty / SalesRQty are the kitchen issue and issue-return quantities.
/// </summary>
public class RawMaterialStockRow
{
    /// <summary>9999 = warehouse, else Department.ID (nvarchar in the stock tables).</summary>
    public string ShopId { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public int RawMeterialId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public DateTime? ExpireDate { get; set; }
    public decimal CPU { get; set; }
    public decimal RcvQty { get; set; }
    public decimal BonusQty { get; set; }
    public decimal SalesQty { get; set; }
    public decimal SalesRQty { get; set; }
    public decimal SupRetQty { get; set; }
    public decimal DMLQty { get; set; }
    public decimal WoffQty { get; set; }
    public decimal WonQty { get; set; }
    public decimal BalQty { get; set; }
    public decimal BalanceValue { get; set; }
}

// ---------- RawMaterial Consumption Report (legacy FrmRawMaterialConsumtionController, R002) ----------

public class RawMaterialConsumptionReportRequest
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }

    /// <summary>-1 = all groups.</summary>
    public int GroupId { get; set; } = -1;

    /// <summary>-1 = all raw materials.</summary>
    public int RawMaterialId { get; set; } = -1;

    /// <summary>-1 = every kitchen, else Department.ID (Sale.Department).</summary>
    public int KitchenId { get; set; } = -1;

    /// <summary>Summary also lists the non-inventory items sold (legacy sub-report).</summary>
    public bool Summary { get; set; }
}

/// <summary>
/// One raw material used by one sold line (GetRawMaterialConsumtion). Quantities are in recipe units;
/// RawMaterialCPU is the cost of the quantity kept (used - returned). SaleQty / SaleItemPrice are set only on
/// the first raw material of each sold line (0 on the others), so they add up once.
/// </summary>
public class RawMaterialConsumptionRow
{
    public string Invoice { get; set; } = string.Empty;
    public DateTime? SaleDT { get; set; }
    public int RawMaterialId { get; set; }
    public string RawMaterialName { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public string SaleItemName { get; set; } = string.Empty;

    /// <summary>Item, Option or Addons.</summary>
    public string SaleItemGroup { get; set; } = string.Empty;
    public decimal RawMaterialSQty { get; set; }
    public decimal RawMaterialRQty { get; set; }
    public decimal RawMaterialCPU { get; set; }
    public decimal SaleQty { get; set; }
    public decimal SaleItemPrice { get; set; }
}

/// <summary>Non-inventory items sold in the period (SP_GetItemWiseSaleReportNonInventory), for the summary.</summary>
public class NonInventorySaleRow
{
    public string ItemId { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public decimal RPU { get; set; }
    public decimal SaleQty { get; set; }
    public decimal DiscAmount { get; set; }
    public decimal ServiceCharge { get; set; }
    public decimal Vat { get; set; }
    public decimal SaleAmount { get; set; }
}

public class RawMaterialConsumptionReport : ReportResponse<RawMaterialConsumptionRow>
{
    public List<NonInventorySaleRow> NonInventory { get; set; } = new();
}


// ---------- Raw Material Receive Report (legacy ReceiveReportRestuarantController, R003) ----------

public enum ReceiveReportType
{
    Details = 0,
    Summary = 1,
    SupplierSummary = 2
}

public class RawMaterialReceiveReportRequest
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }

    /// <summary>-1 = every supplier.</summary>
    public int SupplierId { get; set; } = -1;

    /// <summary>-1 = all groups.</summary>
    public int GroupId { get; set; } = -1;

    /// <summary>-1 = all raw materials.</summary>
    public int RawMaterialId { get; set; } = -1;

    public ReceiveReportType Type { get; set; } = ReceiveReportType.Details;
}

/// <summary>
/// Details (SP_ReportRawMaterialRcvDetails): one received line, or a supplier return of it (RowType RETURN,
/// negative quantity and amount, shown under the challan it came from). Quantities in purchase units.
/// </summary>
public class RawMaterialReceiveDetailRow
{
    public string ChallanNo { get; set; } = string.Empty;
    public string Ref { get; set; } = string.Empty;
    public DateTime? RecDT { get; set; }
    public int RawMeterialID { get; set; }
    public string Name { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public DateTime? ExpireDate { get; set; }
    public decimal CPU { get; set; }
    public decimal QtyRec { get; set; }
    public decimal BonusQty { get; set; }
    public decimal AddCost { get; set; }
    public decimal ItemTotalAmt { get; set; }

    /// <summary>RECEIVE or RETURN.</summary>
    public string RowType { get; set; } = string.Empty;
}

/// <summary>Summary (SP_ReportRawMaterialRcvSummary): per raw material and supplier; ItemTotalAmt includes the added cost.</summary>
public class RawMaterialReceiveSummaryRow
{
    public int RawMeterialID { get; set; }
    public string Name { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public decimal CPU { get; set; }
    public decimal QtyRec { get; set; }
    public decimal BonusQty { get; set; }
    public decimal ItemTotalAmt { get; set; }
}

/// <summary>Supplier Summary (SP_ReportRawMaterialRcvSummarySupplier): amount received per supplier, added cost included.</summary>
public class RawMaterialReceiveSupplierRow
{
    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public decimal ItemTotalAmt { get; set; }
}

/// <summary>One of the three lists is filled, by Type.</summary>
public class RawMaterialReceiveReport : ReportHeader
{
    public ReceiveReportType Type { get; set; }
    public List<RawMaterialReceiveDetailRow> Details { get; set; } = new();
    public List<RawMaterialReceiveSummaryRow> Summary { get; set; } = new();
    public List<RawMaterialReceiveSupplierRow> Suppliers { get; set; } = new();
}


// ---------- Raw Material Damage & Lost Report (legacy DamageLostReportRestuarantController, R004) ----------

public class DamageLostReportRequest
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }

    /// <summary>-1 = every supplier.</summary>
    public int SupplierId { get; set; } = -1;

    /// <summary>-1 = all groups.</summary>
    public int GroupId { get; set; } = -1;

    /// <summary>-1 = all raw materials.</summary>
    public int RawMaterialId { get; set; } = -1;
}

/// <summary>
/// One damaged or lost line (SP_ReportRawMaterialDML). DamgeQty is in purchase units (the procedure divides by
/// the conversion rate); UnitName is the line's own unit (UnitId), not the recipe unit the procedure names.
/// </summary>
public class DamageLostRow
{
    public string ChallanNo { get; set; } = string.Empty;
    public DateTime? ReturnDate { get; set; }
    public int RawMeterialID { get; set; }
    public string Name { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public DateTime? ExpireDate { get; set; }
    public decimal ReturnStockCPU { get; set; }
    public decimal DamgeQty { get; set; }
    public string Remarks { get; set; } = string.Empty;
}


// ---------- Raw Material Return Report (legacy SupplierReturnReportController, R005) ----------

/// <summary>Same filters as the damage & lost report.</summary>
public class SupplierReturnReportRequest : DamageLostReportRequest
{
}

/// <summary>
/// One line returned to a supplier (SP_ReportRawMaterialReturn). ReturnQty is in purchase units (the procedure divides
/// by the conversion rate); UnitName is the line's own unit (UnitId). ChallanSL = the receive challan it came from.
/// </summary>
public class SupplierReturnRow
{
    public string ReturnChallanNo { get; set; } = string.Empty;
    public string ChallanSL { get; set; } = string.Empty;
    public DateTime? ReturnDate { get; set; }
    public int RawMeterialID { get; set; }
    public string Name { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public DateTime? ExpireDate { get; set; }
    public decimal ReturnStockCPU { get; set; }
    public decimal ReturnQty { get; set; }
    public string Remarks { get; set; } = string.Empty;
}


// ---------- Periodical Stock Report (legacy PeriodicalStockReportController, R026) ----------

public class PeriodicalStockReportRequest
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int GroupId { get; set; } = -1;
    public int RawMaterialId { get; set; } = -1;

    /// <summary>9999 = warehouse, else Department.ID. Required (legacy: "Select Department").</summary>
    public int LocationId { get; set; }
}

/// <summary>
/// One raw material's movement over the period, in purchase units (UnitName). Closing is today's balance less
/// everything that moved after the period; Opening is Closing less the period's movement.
/// Warehouse: Received = from suppliers, Issued = to kitchens, IssueReturned = back from kitchens,
/// Returned = to suppliers. Kitchen: Received = from the warehouse, Issued = used by sales,
/// IssueReturned = given back by voided sales, Returned = back to the warehouse, Damaged = 0.
/// Gain/Loss = stock count adjustments (net per period, as legacy).
/// </summary>
public class PeriodicalStockRow
{
    public int RawMeterialId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public decimal Opening { get; set; }
    public decimal Received { get; set; }
    public decimal Issued { get; set; }
    public decimal IssueReturned { get; set; }
    public decimal Damaged { get; set; }
    public decimal Returned { get; set; }
    public decimal Gain { get; set; }
    public decimal Loss { get; set; }
    public decimal Closing { get; set; }
    public decimal CPU { get; set; }
}
