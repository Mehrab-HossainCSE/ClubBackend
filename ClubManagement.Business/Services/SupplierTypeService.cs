using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Supplier Type: legacy SupplierTypeManagement (same messages). Legacy shows Delete to every user of the page,
/// so no delete permission is checked. Added on the web: a type that suppliers use is not deleted.
/// </summary>
public class SupplierTypeService : ISupplierTypeService
{
    private const int NameMax = 50;
    private const int UserMax = 50;   // CreateBy / UpdateBy

    private readonly ISupplierTypeRepository _types;

    public SupplierTypeService(ISupplierTypeRepository types)
    {
        _types = types;
    }

    public Task<List<SupplierTypeDto>> GetAsync() => _types.GetAllAsync();

    public async Task<Result<SupplierTypeDto>> SaveAsync(SaveSupplierTypeRequest request, string userId)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
            return Result<SupplierTypeDto>.Fail("Supplier Type is required...");
        if (name.Length > NameMax)
            return Result<SupplierTypeDto>.Fail($"Supplier type can be at most {NameMax} characters.");

        var user = SetupRules.FitUser(userId, UserMax);
        SetupSaveStatus status;
        int id;
        if (request.Id is > 0)
        {
            id = request.Id.Value;
            status = await _types.UpdateAsync(id, name, user);
        }
        else
        {
            (status, id) = await _types.InsertAsync(name, user);
        }

        return status switch
        {
            SetupSaveStatus.Saved => SetupRules.Saved(new SupplierTypeDto { Id = id, Name = name }, "Saved Successfully"),
            SetupSaveStatus.NameExists => Result<SupplierTypeDto>.Fail($"A supplier type named \"{name}\" already exists."),
            _ => Result<SupplierTypeDto>.Fail("This supplier type was not found. Reload the page and try again."),
        };
    }

    public async Task<Result> DeleteAsync(int id)
    {
        var name = await _types.GetNameAsync(id);
        if (name is null)
            return Result.Fail("This supplier type was not found. Reload the page and try again.");

        var usage = await _types.GetUsageAsync(id);
        if (usage.Count > 0)
            return Result.Fail($"\"{name}\" is in use and can't be deleted: {SetupRules.UsageText(usage)}.");

        return await _types.DeleteAsync(id)
            ? Result.Success("Deleted Successfully")
            : Result.Fail("This supplier type was not found. Reload the page and try again.");
    }
}
