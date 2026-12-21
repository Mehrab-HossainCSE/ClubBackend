using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

/// <summary>Option and Addons: what can be added to an item on the order, with its kitchen, price and flags.</summary>
public interface IOptionAddonService
{
    Task<OptionAddonsResponse> GetAsync(OptionAddonKind kind, string userId, bool isSuperUser);
    Task<Result<OptionAddonDto>> SaveAsync(OptionAddonKind kind, SaveOptionAddonRequest request, string userId);
    Task<Result> DeleteAsync(OptionAddonKind kind, string id, string userId, bool isSuperUser);
}
