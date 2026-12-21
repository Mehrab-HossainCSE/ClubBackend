namespace ClubManagement.Models.BackOffice;

public sealed class MemberLedgerReportMember
{
    public string PrvCusID { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;
    public string MembershipNO { get; set; } = string.Empty;
    public string CardNo { get; set; } = string.Empty;
}

public sealed class MemberLedgerReportRequest
{
    public string CustomerId { get; set; } = "ALL";
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public string CardNo { get; set; } = string.Empty;
}

public sealed class MemberLedgerReportRow
{
    public decimal CustomerLedgerID { get; set; }
    public string PrvCusID { get; set; } = string.Empty;
    public decimal? Amount { get; set; }
    public string Description { get; set; } = string.Empty;
    public DateTime? Dates { get; set; }
    public int? UpdateBy { get; set; }
    public DateTime? UpdateDate { get; set; }
    public string Title { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string ClubName { get; set; } = string.Empty;
    public string CardNo { get; set; } = string.Empty;
    public string MembershipNO { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string TOPUPID { get; set; } = string.Empty;
    public string PayType { get; set; } = string.Empty;
    public string BankCreditCardName { get; set; } = string.Empty;
    public string ChequeCardNo { get; set; } = string.Empty;
    public decimal? Balance { get; set; }
    public decimal? Amount2 { get; set; }
    public string Notes { get; set; } = string.Empty;
}
