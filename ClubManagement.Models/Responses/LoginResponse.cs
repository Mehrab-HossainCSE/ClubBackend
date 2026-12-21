namespace ClubManagement.Models.Responses;

public class LoginResponse
{
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Module { get; set; } = string.Empty;
    public string AccessToken { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }

    /// <summary>Development super user: the token is valid for every module.</summary>
    public bool IsSuperUser { get; set; }
}
