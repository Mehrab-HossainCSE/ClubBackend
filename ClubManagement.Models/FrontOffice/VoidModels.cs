using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.FrontOffice;

public class VoidInvoiceResponse
{
    public string Invoice { get; set; } = string.Empty;
    public string MemberName { get; set; } = string.Empty;
    public string CardMembership { get; set; } = string.Empty;
    public List<VoidLineDto> Lines { get; set; } = new();
    public List<VoidReasonDto> Reasons { get; set; } = new();
}

/// <summary>A sale line that is not fully voided yet (legacy SaleRepositories.SelectForVoid).</summary>
public class VoidLineDto
{
    public string ItemId { get; set; } = string.Empty;
    public int ItemSl { get; set; }
    public string OptionsId { get; set; } = string.Empty;
    public string AddonsId { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public decimal Rpu { get; set; }
    public decimal SQty { get; set; }
    public decimal RQty { get; set; }
    public decimal ServiceCharge { get; set; }
    public decimal ScAmt { get; set; }
}

public class VoidReasonDto
{
    public int Id { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class VoidRequest
{
    [Required, MaxLength(50)] public string Invoice { get; set; } = string.Empty;
    [Required(ErrorMessage = "Select Void Reason"), MaxLength(750)] public string Reason { get; set; } = string.Empty;
    public List<VoidLineRequest> Lines { get; set; } = new();
    /// <summary>A waiter with void permission signs in to authorise (legacy FrmVoidUserPermission).</summary>
    [Required(ErrorMessage = "Enter the authorising user name."), MaxLength(50)] public string AuthUserName { get; set; } = string.Empty;
    [Required(ErrorMessage = "Enter the authorising password."), MaxLength(100)] public string AuthPassword { get; set; } = string.Empty;
}

public class VoidLineRequest
{
    [Required, MaxLength(20)] public string ItemId { get; set; } = string.Empty;
    public int ItemSl { get; set; }
    [MaxLength(5)] public string AddonsId { get; set; } = string.Empty;
    [Range(0, 999)] public int VoidQty { get; set; }
}

public class VoidResponse
{
    public string CreditInvoice { get; set; } = string.Empty;
}

public class ReprintSearchItem
{
    public string Invoice { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
}

public enum ReprintType
{
    Both = 0,
    Invoice = 1,
    Kot = 2
}

public class ReprintRequest
{
    [Required, MaxLength(50)] public string Invoice { get; set; } = string.Empty;
    public ReprintType Type { get; set; } = ReprintType.Both;
}

public class InvoiceRequest
{
    [Required, MaxLength(50)] public string Invoice { get; set; } = string.Empty;
}
