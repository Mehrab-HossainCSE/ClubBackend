using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackOffice;

// ---------- Member Category (legacy mem_MemberType) ----------

public class MemberCategoryDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public bool IsSubscribed { get; set; }
    public int MemberCount { get; set; }
}

public class SaveMemberCategoryRequest
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Member category name is required.")]
    [MaxLength(100, ErrorMessage = "Member category name can be at most 100 characters.")]
    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
    public bool IsSubscribed { get; set; }
}

public class MemberDto
{
    public string PrvCusId { get; set; } = string.Empty;
    public string CusCategory { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string ClubName { get; set; } = string.Empty;
    public string CardNo { get; set; } = string.Empty;
    public string MembershipNo { get; set; } = string.Empty;
    public string Active { get; set; } = "YES";
    public bool IsMasterMember { get; set; }
    public decimal CreditLimit { get; set; }
}

public class MembersResponse
{
    public List<MemberDto> Members { get; set; } = new();
    public List<SetupOptionDto> Categories { get; set; } = new();
}

public class SaveMemberRequest
{
    public string? PrvCusId { get; set; }

    [Required(ErrorMessage = "Customer name is required.")]
    [MaxLength(100)]
    public string CusName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Select a member category.")]
    public string CusCategory { get; set; } = string.Empty;

    [MaxLength(33)]
    public string Phone { get; set; } = string.Empty;
    [MaxLength(50)]
    public string Email { get; set; } = string.Empty;
    [MaxLength(100)]
    public string ClubName { get; set; } = string.Empty;
    [MaxLength(50)]
    public string CardNo { get; set; } = string.Empty;
    [MaxLength(50)]
    public string MembershipNo { get; set; } = string.Empty;
    public string Active { get; set; } = "YES";
    public bool IsMasterMember { get; set; }
    public decimal CreditLimit { get; set; }
    [MaxLength(20)]
    public string? Pin { get; set; }
}

public class MemberLookupDto
{
    public string PrvCusId { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;
    public string CusCategory { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string ClubName { get; set; } = string.Empty;
    public string CardNo { get; set; } = string.Empty;
    public string MembershipNo { get; set; } = string.Empty;
    public decimal Balance { get; set; }
}

public class MemberTopupRequest
{
    [Required]
    public string CardOrMembershipNo { get; set; } = string.Empty;
    [Range(typeof(decimal), "0.01", "79228162514264337593543950335", ErrorMessage = "Enter an amount.")]
    public decimal Amount { get; set; }
    [Required]
    public string PayType { get; set; } = string.Empty;
    public string? BankCardName { get; set; }
    public string? ChequeCardNo { get; set; }
    public string? Notes { get; set; }
}

public class MemberTopupPayTypeRequest
{
    [Required]
    public string TopupId { get; set; } = string.Empty;
    [Required]
    public string PayType { get; set; } = string.Empty;
    public string? BankCardName { get; set; }
    public string? ChequeCardNo { get; set; }
}

public class MemberTopupDto
{
    public string TopupId { get; set; } = string.Empty;
    public string MemberId { get; set; } = string.Empty;
    public string MemberName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime Date { get; set; }
    public string PayType { get; set; } = string.Empty;
    public string BankCardName { get; set; } = string.Empty;
    public string ChequeCardNo { get; set; } = string.Empty;
}

public class ChangeMemberPinRequest
{
    [Required]
    public string CardNo { get; set; } = string.Empty;
    [Required]
    public string CurrentPin { get; set; } = string.Empty;
    [Required]
    [MinLength(4)]
    [MaxLength(20)]
    public string NewPin { get; set; } = string.Empty;
}
