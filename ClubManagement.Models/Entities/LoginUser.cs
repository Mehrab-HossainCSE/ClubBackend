namespace ClubManagement.Models.Entities;

/// <summary>
/// A user found by the login queries, from either UsersSM (back office users)
/// or WaiterSetup (front office waiters).
/// </summary>
public class LoginUser
{
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;

    /// <summary>UsersSM.up02 – Back Office access. Always false for waiters.</summary>
    public bool HasBackOfficeAccess { get; set; }

    /// <summary>The development super user (DevSuperUserSettings): every module, every permission.</summary>
    public bool IsSuperUser { get; set; }
}
