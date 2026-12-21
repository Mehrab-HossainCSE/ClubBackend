using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

/// <summary>Item: what is sold, with its category, kitchen, prices and flags.</summary>
public interface IItemService
{
    Task<ItemsResponse> GetAsync(string userId, bool isSuperUser);
    Task<Result<ItemDto>> SaveAsync(SaveItemRequest request, string userId);
    Task<Result> DeleteAsync(int id, string userId, bool isSuperUser);
}
