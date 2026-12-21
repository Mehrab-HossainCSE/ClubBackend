namespace ClubManagement.Models.Responses;

public class DashboardResponse
{
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Module { get; set; } = string.Empty;
    public DateTime ServerDate { get; set; }
}
