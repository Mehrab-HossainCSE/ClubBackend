namespace ClubManagement.Models.BackOffice;

// ---------- Member Wise Consumption Report (legacy FrmMemberWiseConsumptionController, R033) ----------
// The RawMaterial Consumption Report (R002) for one master member's sales, or all. Rows and the non-inventory
// list have the R002 shape (RawMaterialConsumptionRow, NonInventorySaleRow, RawMaterialConsumptionReport).

public class MemberConsumptionReportRequest
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }

    /// <summary>-1 = all groups.</summary>
    public int GroupId { get; set; } = -1;

    /// <summary>-1 = all raw materials.</summary>
    public int RawMaterialId { get; set; } = -1;

    /// <summary>-1 = every kitchen, else Department.ID (Sale.Department).</summary>
    public int KitchenId { get; set; } = -1;

    /// <summary>"ALL", or the PrvCusID of a master member (legacy CLHelper.SelectAllMasterMember).</summary>
    public string? PrvCusId { get; set; } = MemberConsumptionReportMember.All;

    /// <summary>Summary also lists the non-inventory items the member bought (legacy sub-report).</summary>
    public bool Summary { get; set; }
}

/// <summary>A master member for the filter (Customer.IsMasterMember = 1, by name, as legacy).</summary>
public class MemberConsumptionReportMember
{
    public const string All = "ALL";

    public string PrvCusId { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;
    public string MembershipNo { get; set; } = string.Empty;
    public string CardNo { get; set; } = string.Empty;
}

public class MemberConsumptionReport : RawMaterialConsumptionReport
{
    /// <summary>The member chosen, or null for all members.</summary>
    public MemberConsumptionReportMember? Member { get; set; }
}
