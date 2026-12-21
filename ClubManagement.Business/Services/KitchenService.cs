using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Kitchen Management: legacy DepartmentManagement (same required-field messages).
/// Added on the web, as agreed: a name may be used once, the printer is typed (a browser cannot list
/// installed printers), and a kitchen that anything still refers to is not deleted.
/// </summary>
public class KitchenService : IKitchenService
{
    private const int NameMax = 80;
    private const int PrinterMax = 255;
    private const int UserNameMax = 30;   // CreatedBy / UpdatedBy

    private readonly IKitchenRepository _kitchens;
    private readonly IUserPermissionRepository _permissions;

    public KitchenService(IKitchenRepository kitchens, IUserPermissionRepository permissions)
    {
        _kitchens = kitchens;
        _permissions = permissions;
    }

    public async Task<KitchensResponse> GetAsync(string userId, bool isSuperUser) => new()
    {
        Kitchens = await _kitchens.GetAllAsync(),
        PrinterNames = await _kitchens.GetPrinterNamesAsync(),
        CanDelete = await CanDeleteAsync(userId, isSuperUser)
    };

    public async Task<Result<KitchenDto>> SaveAsync(SaveKitchenRequest request, string userId)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        var printer = request.PrinterName?.Trim() ?? string.Empty;

        if (name.Length == 0)
            return Result<KitchenDto>.Fail("Kitchen Name is required...");
        if (name.Length > NameMax)
            return Result<KitchenDto>.Fail($"Kitchen name can be at most {NameMax} characters.");
        if (printer.Length == 0)
            return Result<KitchenDto>.Fail("Printer name is required...");
        if (printer.Length > PrinterMax)
            return Result<KitchenDto>.Fail($"Printer name can be at most {PrinterMax} characters.");

        var user = userId.Length > UserNameMax ? userId[..UserNameMax] : userId;
        SetupSaveStatus status;
        int id;
        if (request.Id is > 0)
        {
            id = request.Id.Value;
            status = await _kitchens.UpdateAsync(id, name, printer, user);
        }
        else
        {
            (status, id) = await _kitchens.InsertAsync(name, printer, user);
        }

        return status switch
        {
            SetupSaveStatus.Saved => Saved(new KitchenDto { Id = id, Name = name, PrinterName = printer }),
            SetupSaveStatus.NameExists => Result<KitchenDto>.Fail($"A kitchen named \"{name}\" already exists."),
            _ => Result<KitchenDto>.Fail("This kitchen was not found. Reload the page and try again.")
        };
    }

    public async Task<Result> DeleteAsync(int id, string userId, bool isSuperUser)
    {
        if (!await CanDeleteAsync(userId, isSuperUser))
            return Result.Fail("Permission Deny");

        var name = await _kitchens.GetNameAsync(id);
        if (name is null)
            return Result.Fail("This kitchen was not found. Reload the page and try again.");

        var usage = await _kitchens.GetUsageAsync(id);
        if (usage.Count > 0)
        {
            var uses = string.Join(", ", usage.Select(u => $"{u.Count} {u.Label}"));
            return Result.Fail($"\"{name}\" is in use and can't be deleted: {uses}.");
        }

        return await _kitchens.DeleteAsync(id)
            ? Result.Success("Data Deleted Successfully")
            : Result.Fail("This kitchen was not found. Reload the page and try again.");
    }

    private async Task<bool> CanDeleteAsync(string userId, bool isSuperUser) =>
        isSuperUser || await _permissions.HasDeletePermissionAsync(userId);

    private static Result<KitchenDto> Saved(KitchenDto kitchen)
    {
        var result = Result<KitchenDto>.Success(kitchen);
        result.Messages.Add("Saved Successfully");
        return result;
    }
}
