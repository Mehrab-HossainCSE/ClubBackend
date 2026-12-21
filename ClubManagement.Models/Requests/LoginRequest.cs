using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.Requests;

public class LoginRequest
{
    [Required(ErrorMessage = "Username is required.")]
    [MaxLength(50)]
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [MaxLength(100)]
    public string Password { get; set; } = string.Empty;

    /// <summary>FrontOffice, BackOffice or CustomerDisplay.</summary>
    [Required(ErrorMessage = "Module is required.")]
    public string Module { get; set; } = string.Empty;
}
