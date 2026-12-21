using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Item: legacy ItemCreateUI ("Item Management"). Required as legacy: category, kitchen, item name and regular
/// price, and the item printer when item-wise printers are on; empty HH price, VAT, SD and profit save as 0.
/// Names may repeat, as legacy (the live data has repeated names). Delete needs UsersSM.isDeletePermission, as
/// legacy; legacy refused an item in sales or item options, and the web also refuses one that recipes, stock,
/// open orders and the other records below refer to.
/// Fixed on the web: legacy's Update always failed (its SQL wrote "CPU = ," for the hidden cost) and put
/// Item Name 2 into UpdatedBy.
/// </summary>
public class ItemService : IItemService
{
    private const int UserMax = 50;   // Items.CreatedBy / UpdatedBy nvarchar(50)

    private readonly IItemRepository _items;
    private readonly IUserPermissionRepository _permissions;

    public ItemService(IItemRepository items, IUserPermissionRepository permissions)
    {
        _items = items;
        _permissions = permissions;
    }

    public async Task<ItemsResponse> GetAsync(string userId, bool isSuperUser)
    {
        var brands = await _items.GetBrandsAsync();
        brands.Insert(0, new SetupOptionDto { Id = 0, Name = "Non Brand" });
        return new ItemsResponse
        {
            Items = await _items.GetAllAsync(),
            Categories = await _items.GetCategoriesAsync(),
            Kitchens = await _items.GetKitchensAsync(),
            Brands = brands,
            ItemWisePrinter = await _items.IsItemWisePrinterAsync(),
            PrinterNames = await _items.GetPrinterNamesAsync(),
            CanDelete = await CanDeleteAsync(userId, isSuperUser),
        };
    }

    public async Task<Result<ItemDto>> SaveAsync(SaveItemRequest request, string userId)
    {
        var categoryId = request.CategoryId?.Trim() ?? string.Empty;
        if (categoryId.Length == 0 || categoryId.Length > ItemRules.CategoryIdMax)
            return Result<ItemDto>.Fail("Category is required");
        if (request.KitchenId is not > 0)
            return Result<ItemDto>.Fail("Kitchen is required");

        var problem = SetupRules.CheckLength(request.Name, ItemRules.NameMax, "Item name", out var name);
        if (problem is not null)
            return Result<ItemDto>.Fail(problem);
        if (name.Length == 0)
            return Result<ItemDto>.Fail("Item name is required");
        if (!ItemRules.FitsItemName(name))
            return Result<ItemDto>.Fail("Item name can use English letters, numbers and common symbols only. Use Item name 2 for other scripts.");

        problem = SetupRules.CheckLength(request.NameInvoice, ItemRules.NameMax, "Item name 2", out var nameInvoice);
        if (problem is not null)
            return Result<ItemDto>.Fail(problem);

        if (request.RegularPrice is not { } regularPrice)
            return Result<ItemDto>.Fail("Regular price is required");
        problem = CheckAmount(regularPrice, ItemRules.PriceMax, "Regular price")
                  ?? CheckAmount(request.HhPrice ?? 0m, ItemRules.PriceMax, "HH price")
                  ?? CheckAmount(request.VatPercent ?? 0m, 100m, "VAT")
                  ?? CheckAmount(request.SdPercent ?? 0m, 100m, "SD")
                  ?? CheckAmount(request.ProfitPercent ?? 0m, ItemRules.ProfitMax, "Profit percent");
        if (problem is not null)
            return Result<ItemDto>.Fail(problem);

        if (request.BrandId is < 0)
            return Result<ItemDto>.Fail("Choose a brand.");

        // ItemWisePrinter = 'Y': legacy shows the printer and requires one ("Select Item Printer").
        var itemWisePrinter = await _items.IsItemWisePrinterAsync();
        var printer = string.Empty;
        if (itemWisePrinter)
        {
            problem = SetupRules.CheckLength(request.PrinterName, ItemRules.PrinterMax, "Printer name", out printer);
            if (problem is not null)
                return Result<ItemDto>.Fail(problem);
            if (printer.Length == 0)
                return Result<ItemDto>.Fail("Select Item Printer");
        }

        var isNew = request.Id is not > 0;
        var item = new ItemDto
        {
            Id = isNew ? 0 : request.Id!.Value,
            CategoryId = categoryId,
            KitchenId = request.KitchenId,
            Name = name,
            NameInvoice = nameInvoice,
            RegularPrice = regularPrice,
            HhPrice = request.HhPrice ?? 0m,
            VatPercent = request.VatPercent ?? 0m,
            SdPercent = request.SdPercent ?? 0m,
            ProfitPercent = request.ProfitPercent ?? 0m,
            BrandId = request.BrandId ?? 0,
            PrinterName = printer,
            IsDiscountApplicable = request.IsDiscountApplicable,
            IsOptionsAvailable = request.IsOptionsAvailable,
            IsInventory = request.IsInventory,
            IsHhApplicable = request.IsHhApplicable,
            IsActive = request.IsActive,
            IsPreProduction = request.IsPreProduction,
        };

        var (status, id, itemId) = await _items.SaveAsync(item, itemWisePrinter, SetupRules.FitUser(userId, UserMax));
        item.Id = id;
        item.ItemId = itemId;
        return status switch
        {
            ItemSaveStatus.Saved => SetupRules.Saved(item, isNew ? "Item is inserted" : "Item is Updated"),
            ItemSaveStatus.CategoryNotFound => Result<ItemDto>.Fail("The selected category no longer exists. Reload the page and choose another."),
            ItemSaveStatus.KitchenNotFound => Result<ItemDto>.Fail("The selected kitchen no longer exists. Reload the page and choose another."),
            ItemSaveStatus.BrandNotFound => Result<ItemDto>.Fail("The selected brand no longer exists. Reload the page and choose another."),
            _ => Result<ItemDto>.Fail("This item was not found. Reload the page and try again."),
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
            ? Result.Success("Data Deleted Successfully")
            : Result.Fail("This item was not found. Reload the page and try again.");
    }

    private async Task<bool> CanDeleteAsync(string userId, bool isSuperUser) =>
        isSuperUser || await _permissions.HasDeletePermissionAsync(userId);

    /// <summary>A price or percent from 0 to max with at most 2 decimals (decimal(18,2)); null when valid.</summary>
    private static string? CheckAmount(decimal value, decimal max, string label)
    {
        if (value < 0 || value > max)
            return $"{label} must be from 0 to {max:#,0}.";
        if (decimal.Round(value, ItemRules.Decimals) != value)
            return $"{label} can have at most {ItemRules.Decimals} decimal places.";
        return null;
    }
}
