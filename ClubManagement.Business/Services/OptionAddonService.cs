using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Option (legacy frmOptionsManagement) and Addons (legacy frmAddonsSetup). Required: name and kitchen, as legacy,
/// and the price; empty HH price, shot value, VAT, SD and profit save as 0 (legacy's SQL failed on any empty
/// number). Names are unique, as legacy checked (Options also has a unique index on the name).
/// Delete needs UsersSM.isDeletePermission, as legacy, and is refused while anything refers to the record:
/// legacy checked item options (options) or sales (add-ons) only.
/// Fixed on the web: legacy's option delete removed nothing (it deleted from ItemsOptions instead of Options), and
/// "Select" could be saved as kitchen -1.
/// </summary>
public class OptionAddonService : IOptionAddonService
{
    private readonly IOptionAddonRepository _rows;
    private readonly IUserPermissionRepository _permissions;

    public OptionAddonService(IOptionAddonRepository rows, IUserPermissionRepository permissions)
    {
        _rows = rows;
        _permissions = permissions;
    }

    public async Task<OptionAddonsResponse> GetAsync(OptionAddonKind kind, string userId, bool isSuperUser) => new()
    {
        Rows = await _rows.GetAllAsync(kind),
        Kitchens = await _rows.GetKitchensAsync(),
        CanDelete = await CanDeleteAsync(userId, isSuperUser),
    };

    public async Task<Result<OptionAddonDto>> SaveAsync(OptionAddonKind kind, SaveOptionAddonRequest request, string userId)
    {
        var isOption = kind == OptionAddonKind.Option;
        var nameMax = isOption ? OptionAddonRules.OptionNameMax : OptionAddonRules.AddonNameMax;
        var label = isOption ? "Option" : "Add-on";

        var problem = SetupRules.CheckLength(request.Name, nameMax, $"{label} name", out var name);
        if (problem is not null)
            return Result<OptionAddonDto>.Fail(problem);
        if (name.Length == 0)
            return Result<OptionAddonDto>.Fail(isOption ? "Enter Options Name" : "Enter Addons Name");

        var nameInvoice = string.Empty;
        if (isOption)
        {
            problem = SetupRules.CheckLength(request.NameInvoice, OptionAddonRules.OptionNameMax, "Option name 2", out nameInvoice);
            if (problem is not null)
                return Result<OptionAddonDto>.Fail(problem);
        }

        if (request.KitchenId is not > 0)
            return Result<OptionAddonDto>.Fail("Select Kitchen");

        if (request.Price is not { } price)
            return Result<OptionAddonDto>.Fail("Price is required");
        var hhPrice = isOption ? request.HhPrice ?? 0m : 0m;
        var shotValue = isOption ? request.ShotValue ?? 0m : 0m;
        problem = CheckAmount(price, OptionAddonRules.PriceMax, "Price")
                  ?? CheckAmount(hhPrice, OptionAddonRules.PriceMax, "HH price")
                  ?? CheckAmount(shotValue, OptionAddonRules.ShotValueMax, "Shot value")
                  ?? CheckAmount(request.VatPercent ?? 0m, 100m, "VAT")
                  ?? CheckAmount(request.SdPercent ?? 0m, 100m, "SD")
                  ?? CheckAmount(request.ProfitPercent ?? 0m, OptionAddonRules.ProfitMax, "Profit percent");
        if (problem is not null)
            return Result<OptionAddonDto>.Fail(problem);

        var id = request.Id?.Trim() ?? string.Empty;
        var isNew = id.Length == 0;
        var row = new OptionAddonDto
        {
            Id = id,
            Name = name,
            NameInvoice = nameInvoice,
            Price = price,
            HhPrice = hhPrice,
            ShotValue = shotValue,
            KitchenId = request.KitchenId,
            VatPercent = request.VatPercent ?? 0m,
            SdPercent = request.SdPercent ?? 0m,
            ProfitPercent = request.ProfitPercent ?? 0m,
            IsInventory = request.IsInventory,
        };

        // Options.UpdateBy nvarchar(50), AddonsSetup.UpdateBy nvarchar(350).
        var (status, savedId) = await _rows.SaveAsync(kind, row, SetupRules.FitUser(userId, isOption ? 50 : 350));
        row.Id = savedId;
        return status switch
        {
            OptionAddonSaveStatus.Saved => SetupRules.Saved(row,
                isOption ? (isNew ? "Data Inserted Successfully" : "Data Updated Successfully") : "Data Successfully Saved"),
            OptionAddonSaveStatus.NameExists => Result<OptionAddonDto>.Fail("This record already exist"),
            OptionAddonSaveStatus.KitchenNotFound => Result<OptionAddonDto>.Fail("The selected kitchen no longer exists. Reload the page and choose another."),
            OptionAddonSaveStatus.NoFreeCode => Result<OptionAddonDto>.Fail(isOption
                ? "No new option code is free (the last is O999). Nothing was saved."
                : "No new add-on code is free (the last is A9999). Nothing was saved."),
            _ => Result<OptionAddonDto>.Fail("This record was not found. Reload the page and try again."),
        };
    }

    public async Task<Result> DeleteAsync(OptionAddonKind kind, string id, string userId, bool isSuperUser)
    {
        if (!await CanDeleteAsync(userId, isSuperUser))
            return Result.Fail("Permission Deny");

        id = id?.Trim() ?? string.Empty;
        if (id.Length == 0)
            return Result.Fail("No data for delete");

        var name = await _rows.GetNameAsync(kind, id);
        if (name is null)
            return Result.Fail("This record was not found. Reload the page and try again.");

        var usage = await _rows.GetUsageAsync(kind, id);
        if (usage.Count > 0)
            return Result.Fail($"\"{name.Trim()}\" is in use and can't be deleted: {SetupRules.UsageText(usage)}.");

        return await _rows.DeleteAsync(kind, id)
            ? Result.Success("Data Deleted Successfully")
            : Result.Fail("This record was not found. Reload the page and try again.");
    }

    private async Task<bool> CanDeleteAsync(string userId, bool isSuperUser) =>
        isSuperUser || await _permissions.HasDeletePermissionAsync(userId);

    /// <summary>A price or percent from 0 to max with at most 2 decimals (decimal(18,2)); null when valid.</summary>
    private static string? CheckAmount(decimal value, decimal max, string label)
    {
        if (value < 0 || value > max)
            return $"{label} must be from 0 to {max:#,0}.";
        if (decimal.Round(value, OptionAddonRules.Decimals) != value)
            return $"{label} can have at most {OptionAddonRules.Decimals} decimal places.";
        return null;
    }
}
