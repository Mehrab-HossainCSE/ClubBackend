namespace ClubManagement.Models.Common;

/// <summary>
/// A built-in super user for local development only ("DevSuperUser" section).
/// It is not stored in the database. Program.cs forces <see cref="Enabled"/> off
/// outside the Development environment, whatever the configuration says.
/// The super user can sign in to every module and passes every permission check.
/// </summary>
public class DevSuperUserSettings
{
    public const string SectionName = "DevSuperUser";

    /// <summary>JWT claim set on the super user's token.</summary>
    public const string ClaimType = "superuser";

    public bool Enabled { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string DisplayName { get; set; } = "Administrator";

    /// <summary>True when the super user is on and the credentials are its own (user name ignores case, password does not).</summary>
    public bool Matches(string? userName, string? password) =>
        Enabled
        && !string.IsNullOrWhiteSpace(UserName)
        && !string.IsNullOrEmpty(Password)
        && string.Equals(userName?.Trim(), UserName, StringComparison.OrdinalIgnoreCase)
        && string.Equals(password, Password, StringComparison.Ordinal);
}
