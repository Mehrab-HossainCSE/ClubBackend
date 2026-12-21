using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Non Saleble Item: legacy frmNonSalebleInventory. Required as legacy: item name ("Item Name is required") and
/// category ("Select Category"); the cost price is required too (legacy crashed on an empty or non-numeric one).
/// Delete needs UsersSM.isDeletePermission, as legacy.
/// Added on the web: names are unique (any case), and delete is refused while purchases, damages or stock refer to
/// the item (legacy deleted it and left them pointing at nothing).
/// </summary>
public class NonSalebleItemService : INonSalebleItemService
{
    private const int UserMax = 50;   // NonSalebleInventory.CreateBy / UpdateBy nvarchar(50)

    private readonly INonSalebleItemRepository _items;
    private readonly IUserPermissionRepository _permissions;

    public NonSalebleItemService(INonSalebleItemRepository items, IUserPermissionRepository permissions)
    {
        _items = items;
        _permissions = permissions;
    }

    public async Task<NonSalebleItemsResponse> GetAsync(string userId, bool isSuperUser) => new()
    {
        Items = await _items.GetAllAsync(),
        Categories = await _items.GetCategoriesAsync(),
        CanDelete = await CanDeleteAsync(userId, isSuperUser),
    };

    public async Task<Result<NonSalebleItemDto>> SaveAsync(SaveNonSalebleItemRequest request, string userId)
    {
        var problem = SetupRules.CheckLength(request.Name, NonSalebleItemRules.NameMax, "Item name", out var name);
        if (problem is not null)
            return Result<NonSalebleItemDto>.Fail(problem);
        if (name.Length == 0)
            return Result<NonSalebleItemDto>.Fail("Item Name is required");
        if (request.CategoryId is not > 0)
            return Result<NonSalebleItemDto>.Fail("Select Category");
        if (request.CostValue is not { } cost)
            return Result<NonSalebleItemDto>.Fail("Cost price is required");
        if (cost < 0 || cost > NonSalebleItemRules.CostMax)
            return Result<NonSalebleItemDto>.Fail($"Cost price must be from 0 to {NonSalebleItemRules.CostMax:#,0}.");
        if (decimal.Round(cost, 2) != cost)
            return Result<NonSalebleItemDto>.Fail("Cost price can have at most 2 decimal places.");

        var isNew = request.Id is not > 0;
        var (status, id, itemId, categoryName) = await _items.SaveAsync(
            isNew ? 0 : request.Id!.Value, name, request.CategoryId.Value, cost, SetupRules.FitUser(userId, UserMax));

        return status switch
        {
            NonSalebleSaveStatus.Saved => SetupRules.Saved(
                new NonSalebleItemDto { Id = id, ItemId = itemId, Name = name, CategoryId = request.CategoryId.Value, CategoryName = categoryName, CostValue = cost },
                isNew ? "Saved Successfully" : "Updated Successfully"),
            NonSalebleSaveStatus.NameExists => Result<NonSalebleItemDto>.Fail($"An item named \"{name}\" already exists."),
            NonSalebleSaveStatus.CategoryNotFound => Result<NonSalebleItemDto>.Fail("The selected category no longer exists. Reload the page and choose another."),
            _ => Result<NonSalebleItemDto>.Fail("This item was not found. Reload the page and try again."),
        };
    }

    public async Task<Result> DeleteAsync(int id, string userId, bool isSuperUser)
    {
        if (!await CanDeleteAsync(userId, isSuperUser))
            return Result.Fail("Permission Deny");

        var key = await _items.GetKeyAsync(id);
        if (key is not { } item)
            return Result.Fail("This item was not found. Reload the page and try again.");

        var usage = await _items.GetUsageAsync(item.ItemId);
        if (usage.Count > 0)
            return Result.Fail($"\"{item.Name.Trim()}\" is in use and can't be deleted: {SetupRules.UsageText(usage)}.");

        return await _items.DeleteAsync(id)
            ? Result.Success("Item Deleted Successfully")
            : Result.Fail("This item was not found. Reload the page and try again.");
    }

    private async Task<bool> CanDeleteAsync(string userId, bool isSuperUser) =>
        isSuperUser || await _permissions.HasDeletePermissionAsync(userId);
}
