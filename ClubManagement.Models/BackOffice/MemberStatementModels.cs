using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackOffice;

// Reports > Member Contribution Report (legacy R022) and Email Member Ledger (legacy R023).
// Both return a SalesReportPage: one page of rows with the totals of the whole report.

public class MemberContributionRequest
{
    [Range(2000, 2100, ErrorMessage = "Choose a year.")]
    public int Year { get; set; }

    [Range(1, 12, ErrorMessage = "Choose a month.")]
    public int Month { get; set; }

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;

    /// <summary>True returns every row on one page, for printing.</summary>
    public bool AllPages { get; set; }

    /// <summary>True reads the database again; false may use the rows read when the report was generated.</summary>
    public bool Refresh { get; set; }
}

/// <summary>SP_Report_CusotmerContribution: one member's contribution of the month.</summary>
public class MemberContributionRow
{
    public string MembershipNO { get; set; } = string.Empty;
    public string CardNo { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;
    public int AdultMemberCount { get; set; }
    public int ChildMemberCount { get; set; }
    public decimal CommisionAmount { get; set; }
}

/// <summary>The two reports of the legacy form: Summary = Member Ledger Report, Details = Member Sales Details Report.</summary>
public static class MemberLedgerEmailType
{
    public const string Summary = "Summary";
    public const string Details = "Details";
}

public class MemberLedgerEmailRequest
{
    /// <summary>Customer.PrvCusID of a master member.</summary>
    public string? MemberId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }

    /// <summary>Summary or Details.</summary>
    public string? Type { get; set; }

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
    public bool AllPages { get; set; }
    public bool Refresh { get; set; }
}

public class SendMemberLedgerRequest
{
    public string? MemberId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string? Type { get; set; }

    [Required(ErrorMessage = "Enter the subject.")]
    [MaxLength(200, ErrorMessage = "Subject can be at most 200 characters.")]
    public string Subject { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter the message.")]
    [MaxLength(4000, ErrorMessage = "Message can be at most 4000 characters.")]
    public string Body { get; set; } = string.Empty;
}

public class MemberLedgerEmailMember
{
    public string PrvCusId { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;
    public string MembershipNo { get; set; } = string.Empty;
    public string CardNo { get; set; } = string.Empty;
}

public class MemberLedgerEmailLookups
{
    /// <summary>Master members only, as legacy SelectAllMasterMember.</summary>
    public List<MemberLedgerEmailMember> Members { get; set; } = new();

    /// <summary>False while the Email section of the API settings is empty: reports can be viewed but not sent.</summary>
    public bool IsEmailReady { get; set; }
}

/// <summary>Who the ledger goes to: the chosen member's e-mail address.</summary>
public class MemberLedgerRecipient
{
    /// <summary>Valid addresses, separated by ", "; empty when the member has none.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>Why nothing can be sent to this member; empty when it can.</summary>
    public string Problem { get; set; } = string.Empty;
}

/// <summary>The member as stored.</summary>
public class MemberStatementMember
{
    public string PrvCusID { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;
    public string CardNo { get; set; } = string.Empty;
    public string MembershipNO { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    /// <summary>YES or NO.</summary>
    public string Active { get; set; } = string.Empty;
}

/// <summary>CustomerLedger of one member over a period.</summary>
public class MemberLedger
{
    /// <summary>Sum of every amount before the period.</summary>
    public decimal Opening { get; set; }
    public List<MemberLedgerEntry> Entries { get; set; } = new();
}

/// <summary>One ledger line, as SP_ReportCustomerLedger returns it.</summary>
public class MemberLedgerEntry
{
    public DateTime? Dates { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public string PayType { get; set; } = string.Empty;
    public string BankCreditCardName { get; set; } = string.Empty;
    public decimal Amount { get; set; }

    /// <summary>The balance after this line; on the opening line the opening balance.</summary>
    public decimal Balance { get; set; }

    /// <summary>Procedure column Amount2: the opening balance on the opening line, else Amount. Adds up to the closing balance.</summary>
    public decimal ClosingPart { get; set; }
}

/// <summary>One sold or cancelled line (same rows as SP_GetSalesDetailsMemberReportEmail).</summary>
public class MemberInvoiceLine
{
    public string PrvCustId { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string CardNo { get; set; } = string.Empty;
    public string MembershipNo { get; set; } = string.Empty;

    /// <summary>For a cancelled line the invoice of the cancellation.</summary>
    public string Invoice { get; set; } = string.Empty;
    public DateTime? SaleDT { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public decimal RPU { get; set; }
    public decimal SQty { get; set; }

    /// <summary>The quantity printed: 0 on an item sold through its options, which carry the quantity.</summary>
    public decimal SQty2 { get; set; }
    public decimal VatAmt { get; set; }
    public decimal DiscAmt { get; set; }
    public decimal SrvChrg { get; set; }

    /// <summary>Crystal formula TotalAmnt.</summary>
    public decimal TotalAmount => SQty switch
    {
        > 0 => SQty * RPU - DiscAmt + SrvChrg + VatAmt,
        < 0 => -(-SQty * RPU - DiscAmt + SrvChrg + VatAmt),
        _ => 0
    };
}
