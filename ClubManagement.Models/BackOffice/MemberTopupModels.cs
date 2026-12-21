using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackOffice;

// Back Office > Member > Member Topup (legacy frmCustomerTopUp), also opened from the dashboard's Topup tile.

/// <summary>What the topup page needs before a member is found.</summary>
public class MemberTopupInitDto
{
    /// <summary>PaymentTypeManagement names, in table order (legacy combo).</summary>
    public List<string> PaymentTypes { get; set; } = new();
    /// <summary>CreditCardList card names: the list shown for CARD.</summary>
    public List<string> Cards { get; set; } = new();
    /// <summary>BANKLIST bank names: the list shown for CHEQUE and BANK TRANSFER.</summary>
    public List<string> Banks { get; set; } = new();
    /// <summary>Unpaid invoices are listed and can be marked paid (setting MemberTopup:WithInvoice).</summary>
    public bool WithInvoice { get; set; }
    /// <summary>A topup above this asks a second time (legacy 30000).</summary>
    public decimal ConfirmAbove { get; set; }
}

/// <summary>One member whose card or membership number matched (several can share a membership number).</summary>
public class TopupMemberMatchDto
{
    public string PrvCusId { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;
    public string CusCategory { get; set; } = string.Empty;
    public string ClubName { get; set; } = string.Empty;
    public string CardNo { get; set; } = string.Empty;
    public string MembershipNo { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

public class TopupMemberSearchDto
{
    /// <summary>The number searched, padded to 5 digits as legacy.</summary>
    public string Searched { get; set; } = string.Empty;
    public List<TopupMemberMatchDto> Members { get; set; } = new();
}

public class TopupUnpaidInvoiceDto
{
    public string Invoice { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
    public decimal NetAmt { get; set; }
    public DateTime? SaleDT { get; set; }
}

/// <summary>The chosen member: details, the master member's balance, the photo and (with invoices) unpaid invoices.</summary>
public class TopupMemberDetailDto : TopupMemberMatchDto
{
    public decimal Balance { get; set; }
    /// <summary>mem_Files.MemImage as a data URL, or null.</summary>
    public string? Photo { get; set; }
    public List<TopupUnpaidInvoiceDto> UnpaidInvoices { get; set; } = new();
}

public class SaveMemberTopupRequest
{
    [Required(ErrorMessage = "Enter Member Card no")]
    [StringLength(10, ErrorMessage = "Find the member again.")]
    public string PrvCusId { get; set; } = string.Empty;

    [Range(typeof(decimal), "0.01", "99999999.99", ErrorMessage = "Enter Amount")]
    public decimal Amount { get; set; }

    [Required(ErrorMessage = "Select a payment type.")]
    [StringLength(50, ErrorMessage = "Select a payment type.")]
    public string PayType { get; set; } = string.Empty;

    [StringLength(250, ErrorMessage = "Bank / card name can be at most 250 characters.")]
    public string? BankCardName { get; set; }

    [StringLength(250, ErrorMessage = "Card / cheque / Trx number can be at most 250 characters.")]
    public string? ChequeCardNo { get; set; }

    [StringLength(500, ErrorMessage = "Notes can be at most 500 characters.")]
    public string? Notes { get; set; }

    /// <summary>Unpaid invoices to mark paid (only with MemberTopup:WithInvoice).</summary>
    public List<string> Invoices { get; set; } = new();
}

/// <summary>The topup receipt (legacy CRTopupInvoice from SP_ReportTopupInvoice).</summary>
public class TopupReceiptDto
{
    public string TopupId { get; set; } = string.Empty;
    public string PrvCusId { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;
    public string ClubName { get; set; } = string.Empty;
    public string CardNo { get; set; } = string.Empty;
    public string MembershipNo { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string PayType { get; set; } = string.Empty;
    public string BankCreditCardName { get; set; } = string.Empty;
    public string ChequeCardNo { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime? DatesTime { get; set; }
    /// <summary>User name of the cashier (UsersSM).</summary>
    public string UpdateBy { get; set; } = string.Empty;
    public decimal CurrentBalance { get; set; }
    public decimal ServiceChargeAmount { get; set; }
}

/// <summary>A topup the repository wrote, for the notification sender.</summary>
public class TopupNotificationDto
{
    public string PrvCusId { get; set; } = string.Empty;
    public string MembershipNo { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string TopupId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal CurrentBalance { get; set; }
    public DateTime TopUpDate { get; set; }
}
