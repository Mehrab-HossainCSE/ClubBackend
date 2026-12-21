using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

/// <summary>Items Options: the option groups the sales screen offers for an item.</summary>
public interface IItemsOptionsService
{
    Task<ItemsOptionsSetupResponse> GetSetupAsync(string userId, bool isSuperUser);
    Task<Result<ItemOptionGroupsResponse>> GetGroupsAsync(string? itemId);
    Task<Result<ItemOptionGroupsResponse>> SaveAsync(SaveItemOptionGroupRequest request, string userId);
    Task<Result> DeleteAsync(DeleteItemOptionGroupRequest request, string userId, bool isSuperUser);
}
