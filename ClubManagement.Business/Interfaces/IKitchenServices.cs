using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

/// <summary>Kitchen Display: legacy frmKitchenDisplay (+ frmModify for Modify / Reject).</summary>
public interface IKitchenDisplayService
{
    Task<Result<KitchenDisplayResponse>> GetAsync(int? kitchenId, string userId, bool isSuperUser);
    Task<Result> AdvanceAsync(AdvanceKotRequest request, string userId, bool isSuperUser);
    Task<Result<KitchenVoidLinesResponse>> GetVoidLinesAsync(string kot, int? kitchenId, string userId, bool isSuperUser);
    Task<Result> VoidAsync(KitchenVoidRequest request, string userId, bool isSuperUser);
}

/// <summary>Item Order Hold: legacy frmItemOrderHold.</summary>
public interface IItemOrderHoldService
{
    Task<List<ItemHoldDto>> GetAsync();
    Task<Result> SaveAsync(SaveItemHoldRequest request);
}
