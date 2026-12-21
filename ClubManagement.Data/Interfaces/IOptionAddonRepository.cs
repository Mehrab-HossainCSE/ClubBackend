using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>Options (legacy frmOptionsManagement) and AddonsSetup (legacy frmAddonsSetup).</summary>
public interface IOptionAddonRepository
{
    Task<List<OptionAddonDto>> GetAllAsync(OptionAddonKind kind);
    Task<List<SetupOptionDto>> GetKitchensAsync();

    /// <summary>An empty Id inserts with the next code. Returns the saved row's code.</summary>
    Task<(OptionAddonSaveStatus Status, string Id)> SaveAsync(OptionAddonKind kind, OptionAddonDto row, string userId);

    /// <summary>The name of the row, or null when it is gone.</summary>
    Task<string?> GetNameAsync(OptionAddonKind kind, string id);
    Task<List<UsageCount>> GetUsageAsync(OptionAddonKind kind, string id);
    Task<bool> DeleteAsync(OptionAddonKind kind, string id);
}
