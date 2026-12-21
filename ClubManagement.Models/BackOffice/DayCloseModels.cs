using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackOffice;

// Day Close & Account Posting (legacy frmSorolBookPosting, the dashboard's Day Close button; menu M009).
// The journals and their JSON shape are the legacy ShopMenuApi.Dto classes, sent to the SOROL API as they were.

/// <summary>One journal line as the SOROL API reads it.</summary>
public class SorolJournalLine
{
    public string? ActCode { get; set; }
    public string? ActName { get; set; }
    public decimal ActAmount { get; set; }
    public string? ActDescript { get; set; }
}

/// <summary>One balanced voucher inside a journal (legacy "Transection").</summary>
public class SorolTransection
{
    public int TransectionNO { get; set; }
    public List<SorolJournalLine> Debit { get; set; } = new();
    public List<SorolJournalLine> Credit { get; set; } = new();
}

/// <summary>Legacy AccountingJournalPostDto.</summary>
public class SorolJournal
{
    public string AccountType { get; set; } = "JV";
    public string TransectionType { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public string? ChequeNo { get; set; }
    public string CostCenterID { get; set; } = string.Empty;
    public string CompanyShortCode { get; set; } = string.Empty;
    public string Remark { get; set; } = string.Empty;
    public string CreateBy { get; set; } = string.Empty;
    public DateTime CreateDate { get; set; }
    public DateTime? ChequeDate { get; set; }
    public List<SorolTransection> Transections { get; set; } = new();
}

/// <summary>A row from the journal queries (legacy JournalRawLine and its subclasses, in one shape).</summary>
public class JournalRawLine
{
    public string? SorolCustomerId { get; set; }
    public string? SupplierID { get; set; }
    public string? PayType { get; set; }
    public string? ActName { get; set; }
    public string? ActCode { get; set; }
    public string? DrCr { get; set; }
    public decimal ActAmount { get; set; }
    public string? ActDescript { get; set; }
}

/// <summary>The COGS query's single row (legacy JournalRawLineCOGS).</summary>
public class JournalCogsLine
{
    public string? ActName { get; set; }
    public string? ActCodeDr { get; set; }
    public string? ActCodeCr { get; set; }
    public decimal ActAmount { get; set; }
    public string? ActDescript { get; set; }
}

/// <summary>Every amount the legacy form showed; all are journal debit totals unless named VAT.</summary>
public class DayCloseAmounts
{
    public decimal Purchase { get; set; }
    public decimal PurchaseReturn { get; set; }
    public decimal Damage { get; set; }
    public decimal Cogs { get; set; }
    public decimal InventoryWriteOn { get; set; }
    public decimal InventoryWriteOff { get; set; }
    public decimal RestaurantSales { get; set; }
    public decimal RestaurantVat { get; set; }
    public decimal BakerySales { get; set; }
    public decimal BakeryVat { get; set; }
    public decimal BeverageSales { get; set; }
    public decimal BeverageVat { get; set; }
    public decimal TotalSales { get; set; }
    public decimal TotalSalesVat { get; set; }
    public decimal Subscription { get; set; }
    public decimal VenueBooking { get; set; }
    public decimal VenueBookingRefund { get; set; }
    public decimal VenueVat { get; set; }
    public decimal EventTicket { get; set; }
    public decimal EventRefund { get; set; }
    public decimal EventVat { get; set; }
    public decimal ServiceSale { get; set; }
    public decimal ServiceRefund { get; set; }
    public decimal ServiceVat { get; set; }
    public decimal TopUp { get; set; }
}

/// <summary>One journal of the day as the page lists it.</summary>
public class DayCloseJournalSummary
{
    public string TransectionType { get; set; } = string.Empty;
    public int Vouchers { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    /// <summary>Vouchers whose debit and credit differ (rounded to 2 places).</summary>
    public int Unbalanced { get; set; }
}

/// <summary>GET DayClose/Load: what would be posted for the date.</summary>
public class DayCloseLoadDto
{
    public DateTime Date { get; set; }
    public DateTime ServerDate { get; set; }
    public DateTime? LastClosedDate { get; set; }
    public bool IsClosed { get; set; }
    /// <summary>The SOROL API address is set (Sorol:ApiBaseUrl).</summary>
    public bool PostingConfigured { get; set; }
    public DayCloseAmounts Amounts { get; set; } = new();
    public List<DayCloseJournalSummary> Journals { get; set; } = new();
    /// <summary>Notes the legacy form showed while loading (e.g. no restaurant sales).</summary>
    public List<string> Notes { get; set; } = new();
}

public class DayClosePostRequest
{
    [Required(ErrorMessage = "Choose the day close date.")]
    public DateTime? Date { get; set; }
}

/// <summary>The row written to DayClose after SOROL accepts the journals (legacy DayCloseCL.DayCloseSave).</summary>
public class DayCloseRecord
{
    public DateTime DayCloseDate { get; set; }
    public decimal PurchaseAmt { get; set; }
    public decimal RestaurentSalesAmt { get; set; }
    public decimal BakerySalesAmt { get; set; }
    public decimal BeverageSalesAmt { get; set; }
    public decimal DamageAmount { get; set; }
    public decimal COGSAmt { get; set; }
    public decimal InventoryWriteOnAmt { get; set; }
    public decimal InventoryWriteOffAmt { get; set; }
    public decimal SaleAmt { get; set; }
    public decimal SubscriptionAmt { get; set; }
    public decimal VenueBookingAmt { get; set; }
    public decimal VenueBookingCancelAmt { get; set; }
    public decimal ServiceAmt { get; set; }
    public decimal EventTicketAmt { get; set; }
    public decimal EventCancelAmt { get; set; }
    public decimal TopUpAmt { get; set; }
    public DateTime PostedDate { get; set; }
    public string PostedBy { get; set; } = string.Empty;
}
