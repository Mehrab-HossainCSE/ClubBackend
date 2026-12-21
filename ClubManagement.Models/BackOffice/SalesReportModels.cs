namespace ClubManagement.Models.BackOffice;

// Reports > Sales Report (legacy R008 - R019, R027, R031).

public enum SalesReportKind
{
    SalesSummary,
    SalesDetails,
    WaiterWise,
    ItemWise,
    CategoryWise,
    MonthWise,
    TopSeller,
    WorstSeller,
    TimeWise,
    MemberSales,
    AreaWise,
    SalesVoid,
    ProductionVsSale,
    PaidUnpaid
}

/// <summary>Filters of every sales report; each report reads its own. "ALL" / -1 = no filter, as legacy.</summary>
public class SalesReportRequest
{
    public const string All = "ALL";

    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }

    /// <summary>Time Wise Sale Report only, as HH:mm.</summary>
    public string? FromTime { get; set; }
    public string? ToTime { get; set; }

    /// <summary>Reports with more than one layout, e.g. Summary / Details; empty = the first one.</summary>
    public string? Type { get; set; }

    public string? CategoryId { get; set; }
    public string? ItemId { get; set; }

    /// <summary>Department.ID.</summary>
    public int KitchenId { get; set; } = -1;

    /// <summary>ServiceCharge.ID: Dine In, Take Away...</summary>
    public int ServiceTypeId { get; set; } = -1;
    public string? WaiterId { get; set; }
    public string? Area { get; set; }

    /// <summary>Customer.PrvCusID.</summary>
    public string? MemberId { get; set; }

    /// <summary>Card or membership number, matched exactly.</summary>
    public string? CardNo { get; set; }
    public int MemberTypeId { get; set; } = -1;
    public int ActiveStatusId { get; set; } = -1;

    /// <summary>ALL, PAID or UNPAID.</summary>
    public string? InvoiceStatus { get; set; }

    // ---------- Paging ----------
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;

    /// <summary>True returns every row on one page, for printing.</summary>
    public bool AllPages { get; set; }

    /// <summary>True reads the database again; false may use the rows read when the report was generated.</summary>
    public bool Refresh { get; set; }
}

// ---------- Filter lists ----------

public class SalesReportOption
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public class SalesReportItemOption : SalesReportOption
{
    public string CategoryId { get; set; } = string.Empty;
}

public class SalesReportLookups
{
    public List<SalesReportOption> Categories { get; set; } = new();
    public List<SalesReportItemOption> Items { get; set; } = new();
    public List<ReportOption> Kitchens { get; set; } = new();
    public List<ReportOption> ServiceTypes { get; set; } = new();
    public List<SalesReportOption> Waiters { get; set; } = new();
    public List<string> Areas { get; set; } = new();
}

public class SalesReportMemberOption
{
    public string PrvCusId { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;
    public string MembershipNo { get; set; } = string.Empty;
    public string CardNo { get; set; } = string.Empty;
    public int MemberTypeId { get; set; }
    public int ActiveStatusId { get; set; }
}

public class SalesReportMemberLookups
{
    public List<SalesReportMemberOption> Members { get; set; } = new();
    public List<ReportOption> MemberTypes { get; set; } = new();
    public List<ReportOption> ActiveStatuses { get; set; } = new();
}

// ---------- The printed report ----------

/// <summary>How the page formats a column's cells.</summary>
public static class SalesReportColumnKind
{
    public const string Text = "text";
    public const string Number = "number";
    public const string Quantity = "quantity";
    public const string Decimal4 = "decimal4";
    public const string Money = "money";
    public const string Date = "date";
    public const string DateTime = "datetime";
}

public class SalesReportColumn
{
    public string Title { get; set; } = string.Empty;
    public string Kind { get; set; } = SalesReportColumnKind.Text;
}

public static class SalesReportLineKind
{
    public const string Group = "group";
    public const string Row = "row";
    public const string Subtotal = "subtotal";
}

public class SalesReportLine
{
    /// <summary>group = heading, row = one row of the report, subtotal = end of a group.</summary>
    public string Kind { get; set; } = SalesReportLineKind.Row;

    /// <summary>0 = outer group.</summary>
    public int Level { get; set; }

    /// <summary>Heading or subtotal text.</summary>
    public string? Label { get; set; }

    /// <summary>The group started on an earlier page.</summary>
    public bool Continued { get; set; }

    /// <summary>One value per column; on a subtotal only the totalled columns have a value.</summary>
    public object?[]? Cells { get; set; }
}

public class SalesReportSummaryLine
{
    public string Label { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

public class SalesReportChart
{
    public string Title { get; set; } = string.Empty;

    /// <summary>money or quantity.</summary>
    public string Kind { get; set; } = SalesReportColumnKind.Money;
    public List<SalesReportChartPoint> Points { get; set; } = new();
}

public class SalesReportChartPoint
{
    public string Label { get; set; } = string.Empty;
    public decimal Value { get; set; }
}

/// <summary>One page of a sales report. Totals always cover the whole report, not the page.</summary>
public class SalesReportPage : ReportHeader
{
    public string Title { get; set; } = string.Empty;
    public bool Landscape { get; set; }
    public List<SalesReportColumn> Columns { get; set; } = new();
    public List<SalesReportLine> Lines { get; set; } = new();

    /// <summary>One value per totalled column, or null when the report has no grand total.</summary>
    public object?[]? GrandTotal { get; set; }

    /// <summary>Amounts under the grand total, e.g. VAT; they cover the whole report too.</summary>
    public List<SalesReportSummaryLine> Summary { get; set; } = new();

    /// <summary>First page only.</summary>
    public List<SalesReportChart> Charts { get; set; } = new();

    public int TotalRows { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int PageCount { get; set; }

    /// <summary>False when the report is too long to print in one go.</summary>
    public bool CanPrintAll { get; set; }
}

// ---------- Rows read from the database ----------

/// <summary>SP_GetSaleSummaryReport (R008) and SP_GetCustomerSaleSummaryReport (R017 Summary): one invoice.</summary>
public class SalesInvoiceRow
{
    public string Invoice { get; set; } = string.Empty;
    public DateTime? SaleDT { get; set; }

    /// <summary>The procedures return the invoice's Area in this column.</summary>
    public string CounterID { get; set; } = string.Empty;
    public string TblNo { get; set; } = string.Empty;
    public string Waiter { get; set; } = string.Empty;
    public decimal TotalAmt { get; set; }
    public decimal ServiceCharge { get; set; }
    public decimal VAT { get; set; }
    public decimal DiscAmt { get; set; }
    public decimal NetAmt { get; set; }

    /// <summary>Sale or Sale Return (R008).</summary>
    public string InvoiceType { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;
    public string CardNo { get; set; } = string.Empty;
    public string MembershipNo { get; set; } = string.Empty;
}

/// <summary>One sold or cancelled line (R009, same rows as SP_GetSalesDetailsReportUrbanSpice).</summary>
public class SalesDetailRow
{
    /// <summary>Sales or Sales Cancel.</summary>
    public string GroupName { get; set; } = string.Empty;
    public string Invoice { get; set; } = string.Empty;
    public DateTime? SaleDT { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public decimal RPU { get; set; }
    public decimal SQty { get; set; }
    public decimal VatAmt { get; set; }
    public decimal DiscAmt { get; set; }
    public decimal SrvChrg { get; set; }

    /// <summary>Crystal formula TotalAmt.</summary>
    public decimal TotalAmount => SQty * RPU;

    /// <summary>Crystal formula NetAmount: a cancelled line's discount is given back.</summary>
    public decimal NetAmount => SQty switch
    {
        > 0 => SQty * RPU - DiscAmt + VatAmt + SrvChrg,
        < 0 => SQty * RPU + DiscAmt + VatAmt + SrvChrg,
        _ => 0
    };
}

/// <summary>SP_GetCashierWiseSaleSummaryReport (R010).</summary>
public class WaiterSaleRow
{
    public string Invoice { get; set; } = string.Empty;
    public DateTime? SaleDT { get; set; }
    public string WaiterId { get; set; } = string.Empty;
    public string Waiter { get; set; } = string.Empty;
    public string MemberId { get; set; } = string.Empty;
    public string MemberName { get; set; } = string.Empty;
    public decimal NetAmt { get; set; }
    public decimal ReturnedAmt { get; set; }

    /// <summary>Crystal formula InvoiceTotal.</summary>
    public decimal InvoiceTotal => NetAmt - ReturnedAmt;
}

/// <summary>SP_GetItemWiseSaleReport, ...Report2, ...Complemn and ...NonInventory (R011).</summary>
public class ItemSaleRow
{
    public string Item_id { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;

    /// <summary>Item, Option or Addons (first layout).</summary>
    public string GroupName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public decimal RPU { get; set; }
    public decimal SaleQty { get; set; }
    public decimal SaleAmount { get; set; }
    public decimal ServiceCharge { get; set; }
    public decimal Vat { get; set; }
    public decimal DiscAmount { get; set; }

    /// <summary>Crystal formula Sales Value.</summary>
    public decimal SalesValue => RPU * SaleQty;
}

/// <summary>SP_GetCategoryWiseSaleReport (R012).</summary>
public class CategorySaleRow
{
    public string Category_Name { get; set; } = string.Empty;
    public decimal SQty { get; set; }
    public decimal NetAmt { get; set; }
}

/// <summary>SP_GetMonthWiseSaleReport (R013).</summary>
public class MonthSaleRow
{
    public string MonthWise { get; set; } = string.Empty;
    public decimal NetAMount { get; set; }
}

/// <summary>SP_GetTopSellerItems / SP_GetWorstSellerItems (R014, R015).</summary>
public class SellerRow
{
    public string PrdCode { get; set; } = string.Empty;
    public string PrdName { get; set; } = string.Empty;
    public decimal Sqty { get; set; }
    public decimal NetAmt { get; set; }
}

/// <summary>SP_GetTimeWiseSaleReport (R016): 24 rows, "0-1" to "23-24".</summary>
public class HourSaleRow
{
    public string Saletime { get; set; } = string.Empty;
    public decimal Sqty { get; set; }
}

/// <summary>SP_GetMemberSaleDetailsReport (R017 Details): one sold line.</summary>
public class MemberSaleLine
{
    public string PrvCusId { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;
    public string MembershipNo { get; set; } = string.Empty;
    public string CardNo { get; set; } = string.Empty;

    /// <summary>The item the line belongs to (options and add-ons sit under their item).</summary>
    public string MainItem { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public decimal RPU { get; set; }
    public decimal SQty { get; set; }
    public decimal VatAmt { get; set; }
    public decimal DiscAmt { get; set; }
    public decimal SrvChrg { get; set; }
}

/// <summary>SP_GetAreaSaleReport (R018): one sold line.</summary>
public class AreaSaleRow
{
    public string AreaName { get; set; } = string.Empty;
    public string Invoice { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public decimal RPU { get; set; }
    public decimal SQty { get; set; }
    public decimal VatAmt { get; set; }
    public decimal SrvChrg { get; set; }
    public decimal TotalAmt { get; set; }
    public decimal NetAmt { get; set; }
}

/// <summary>One voided line (R019, same rows as SP_ReportSalesVoid).</summary>
public class SalesVoidRow
{
    public DateTime? SaleDT { get; set; }
    public DateTime? VoidDate { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string MembershipId { get; set; } = string.Empty;

    /// <summary>The credit invoice made by the void.</summary>
    public string Invoice { get; set; } = string.Empty;
    public string VoidReason { get; set; } = string.Empty;
    public decimal RPU { get; set; }
    public decimal SQty { get; set; }
    public decimal VatAmt { get; set; }
    public decimal DiscAmt { get; set; }
    public decimal SrvChrg { get; set; }

    /// <summary>Crystal formula TotalAmnt.</summary>
    public decimal VoidAmount => SQty * RPU - DiscAmt + SrvChrg + VatAmt;
}

/// <summary>sp_getProductionvsSaleReport (R027).</summary>
public class ProductionSaleRow
{
    public string ItemId { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public DateTime? ProductionDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public decimal ProductionQty { get; set; }
    public DateTime? SaleDate { get; set; }
    public decimal SaleQty { get; set; }
    public decimal BalanceQty { get; set; }
    public decimal Item_RegularPrice { get; set; }
    public string UnitName { get; set; } = string.Empty;

    /// <summary>Crystal formula Total Value.</summary>
    public decimal TotalValue => Item_RegularPrice * BalanceQty;
}

/// <summary>Legacy SaleRepositories.GetPaidUnpaidInvoiceReportData (R031).</summary>
public class PaidUnpaidRow
{
    public string Invoice { get; set; } = string.Empty;
    public DateTime? SaleDT { get; set; }
    public decimal TotalAmt { get; set; }
    public decimal VAT { get; set; }
    public decimal ServiceCharge { get; set; }
    public decimal NetAmt { get; set; }
    public string CusName { get; set; } = string.Empty;
    public string MembershipNo { get; set; } = string.Empty;
    public string CardNo { get; set; } = string.Empty;
    public string MemberPayStatus { get; set; } = string.Empty;
}
