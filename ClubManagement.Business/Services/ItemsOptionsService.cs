using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Items Options: legacy frmItemsOptionsSetup ("Items Options Setup"). Pick a category and an item, then a group of
/// it or a new group ("Is New"), tick the options and set the minimum and maximum. Required as legacy: the item and at
/// least one option ("No Options Selected"). Delete needs UsersSM.isDeletePermission and is refused while sales name
/// the group, as legacy ("This data is in used"); open orders are checked too.
/// Added on the web: minimum and maximum are required (legacy's SQL failed when empty) and checked: the minimum is
/// 0 (optional) or 1 (at least one), the only values the sales screen acts on, and the maximum is not below it.
/// </summary>
public class ItemsOptionsService : IItemsOptionsService
{
    private const int UserMax = 50;   // ItemsOptions.UpdateBy nvarchar(50)

    private readonly IItemsOptionsRepository _repository;
    private readonly IUserPermissionRepository _permissions;

    public ItemsOptionsService(IItemsOptionsRepository repository, IUserPermissionRepository permissions)
    {
        _repository = repository;
        _permissions = permissions;
    }

    public async Task<ItemsOptionsSetupResponse> GetSetupAsync(string userId, bool isSuperUser) => new()
    {
        Categories = await _repository.GetCategoriesAsync(),
        Items = await _repository.GetItemsAsync(),
        Options = await _repository.GetOptionsAsync(),
        CanDelete = await CanDeleteAsync(userId, isSuperUser),
    };

    public async Task<Result<ItemOptionGroupsResponse>> GetGroupsAsync(string? itemId)
    {
        var id = itemId?.Trim() ?? string.Empty;
        if (id.Length == 0 || id.Length > ItemsOptionsRules.ItemIdMax)
            return Result<ItemOptionGroupsResponse>.Fail("Select Item Name");

        var groups = await _repository.GetGroupsAsync(id);
        return groups is null
            ? Result<ItemOptionGroupsResponse>.Fail("This item no longer exists. Reload the page and choose another.")
            : Result<ItemOptionGroupsResponse>.Success(groups);
    }

    public async Task<Result<ItemOptionGroupsResponse>> SaveAsync(SaveItemOptionGroupRequest request, string userId)
    {
        var itemId = request.ItemId?.Trim() ?? string.Empty;
        if (itemId.Length == 0 || itemId.Length > ItemsOptionsRules.ItemIdMax)
            return Result<ItemOptionGroupsResponse>.Fail("Select Item Name");

        var groupName = request.GroupName?.Trim() ?? string.Empty;
        if (groupName.Length > ItemsOptionsRules.GroupNameMax)
            return Result<ItemOptionGroupsResponse>.Fail("Choose the option group again.");

        if (request.MinOption is not { } min)
            return Result<ItemOptionGroupsResponse>.Fail("Enter the minimum (0 or 1).");
        if (min is < 0 or > ItemsOptionsRules.MinOptionMax)
            return Result<ItemOptionGroupsResponse>.Fail("Minimum must be 0 (optional) or 1 (at least one).");
        if (request.MaxOption is not { } max)
            return Result<ItemOptionGroupsResponse>.Fail("Enter the maximum.");
        if (max is < 0 or > ItemsOptionsRules.MaxOptionMax)
            return Result<ItemOptionGroupsResponse>.Fail($"Maximum must be from 0 to {ItemsOptionsRules.MaxOptionMax}.");
        if (max < min)
            return Result<ItemOptionGroupsResponse>.Fail("Maximum can't be less than the minimum.");

        var optionIds = (request.OptionIds ?? new List<string>())
            .Select(o => o?.Trim() ?? string.Empty)
            .Where(o => o.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (optionIds.Count == 0)
            return Result<ItemOptionGroupsResponse>.Fail("No Options Selected");
        if (optionIds.Count > ItemsOptionsRules.OptionsPerGroupMax)
            return Result<ItemOptionGroupsResponse>.Fail($"A group can hold at most {ItemsOptionsRules.OptionsPerGroupMax} options.");
        if (optionIds.Any(o => o.Length > ItemsOptionsRules.OptionIdMax))
            return Result<ItemOptionGroupsResponse>.Fail("One of the selected options no longer exists. Reload the page and select again.");

        var isNew = groupName.Length == 0;
        var (status, savedGroup) = await _repository.SaveAsync(
            itemId, isNew ? null : groupName, min, max, optionIds, SetupRules.FitUser(userId, UserMax));

        switch (status)
        {
            case ItemOptionGroupSaveStatus.ItemNotFound:
                return Result<ItemOptionGroupsResponse>.Fail("This item no longer exists. Reload the page and choose another.");
            case ItemOptionGroupSaveStatus.GroupNotFound:
                return Result<ItemOptionGroupsResponse>.Fail($"Option group {groupName} no longer exists for this item. Reload the page and try again.");
            case ItemOptionGroupSaveStatus.OptionNotFound:
                return Result<ItemOptionGroupsResponse>.Fail("One of the selected options no longer exists. Reload the page and select again.");
            case ItemOptionGroupSaveStatus.NoGroupName:
                return Result<ItemOptionGroupsResponse>.Fail(
                    $"The next group name for this item would be {savedGroup}, longer than the {ItemsOptionsRules.GroupNameMax} characters a group name can have. Add the options to one of the item's groups instead.");
        }

        var groups = await _repository.GetGroupsAsync(itemId) ?? new ItemOptionGroupsResponse { ItemId = itemId };
        return SetupRules.Saved(groups, isNew
            ? $"Data Inserted Successfully. New option group {savedGroup} has {Count(optionIds.Count)}."
            : $"Data Updated Successfully. Option group {savedGroup} has {Count(optionIds.Count)}.");
    }

    public async Task<Result> DeleteAsync(DeleteItemOptionGroupRequest request, string userId, bool isSuperUser)
    {
        if (!await CanDeleteAsync(userId, isSuperUser))
            return Result.Fail("Permission Deny");

        var itemId = request.ItemId?.Trim() ?? string.Empty;
        var groupName = request.GroupName?.Trim() ?? string.Empty;
        if (itemId.Length == 0 || groupName.Length == 0)
            return Result.Fail("No data for delete");

        var usage = await _repository.GetUsageAsync(groupName);
        if (usage.Count > 0)
            return Result.Fail($"Option group {groupName} is in use and can't be deleted: {SetupRules.UsageText(usage)}.");

        return await _repository.DeleteAsync(itemId, groupName)
            ? Result.Success("Data Deleted Successfully")
            : Result.Fail($"Option group {groupName} no longer exists for this item. Reload the page and try again.");
    }

    private async Task<bool> CanDeleteAsync(string userId, bool isSuperUser) =>
        isSuperUser || await _permissions.HasDeletePermissionAsync(userId);

    private static string Count(int n) => n == 1 ? "1 option" : $"{n} options";
}
