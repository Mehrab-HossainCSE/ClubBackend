namespace ClubManagement.Models.BackOffice;

public sealed class MemberReportRequest
{
    public string Category { get; set; } = "-1";
    public string Search { get; set; } = string.Empty;
    public string Active { get; set; } = "ALL";
    public bool NoImage { get; set; }
}

public sealed class MemberReportRow
{
    public string PrvCusID { get; set; } = string.Empty;
    public string CusCategory { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public DateTime? DOB { get; set; }
    public DateTime? Anniversary { get; set; }
    public string CusProfession { get; set; } = string.Empty;
    public string Active { get; set; } = string.Empty;
    public string ClubName { get; set; } = string.Empty;
    public string CardNo { get; set; } = string.Empty;
    public string MembershipNO { get; set; } = string.Empty;
    public decimal? BalanceAmount { get; set; }
    public DateTime? ExpireDate { get; set; }
    public byte[]? Picture { get; set; }
}
