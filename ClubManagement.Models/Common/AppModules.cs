namespace ClubManagement.Models.Common;

/// <summary>
/// Modules a user can sign in to. The value is stored in the JWT "module" claim
/// and is also the authorization policy name for that module's endpoints.
/// </summary>
public static class AppModules
{
    public const string FrontOffice = "FrontOffice";
    public const string BackOffice = "BackOffice";
    public const string CustomerDisplay = "CustomerDisplay";

    public const string ClaimType = "module";

    public static readonly string[] All = { FrontOffice, BackOffice, CustomerDisplay };

    public static string GetDisplayName(string module) => module switch
    {
        FrontOffice => "Front Office",
        BackOffice => "Back Office",
        CustomerDisplay => "Customer Display",
        _ => module
    };
}
