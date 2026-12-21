using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

/// <summary>Non Saleble Item: things the club keeps but does not sell.</summary>
public interface INonSalebleItemService
{
    Task<NonSalebleItemsResponse> GetAsync(string userId, bool isSuperUser);
    Task<Result<NonSalebleItemDto>> SaveAsync(SaveNonSalebleItemRequest request, string userId);
    Task<Result> DeleteAsync(int id, string userId, bool isSuperUser);
}
