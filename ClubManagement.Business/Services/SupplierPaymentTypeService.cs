using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Supplier Payment Type: legacy SupplierPaymentTypeManagement (same messages). Legacy's add and update both
/// fail in SQL; the web saves what the form meant to save. Delete is open to every user of the page, as legacy;
/// a payment type that suppliers use is not deleted.
/// </summary>
public class SupplierPaymentTypeService : ISupplierPaymentTypeService
{
    private const int NameMax = 50;
    private const int UserMax = 30;   // CreatedBy / UpdatedBy

    private readonly ISupplierPaymentTypeRepository _types;

    public SupplierPaymentTypeService(ISupplierPaymentTypeRepository types)
    {
        _types = types;
    }

    public Task<List<SupplierPaymentTypeDto>> GetAsync() => _types.GetAllAsync();

    public async Task<Result<SupplierPaymentTypeDto>> SaveAsync(SaveSupplierPaymentTypeRequest request, string userId)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
            return Result<SupplierPaymentTypeDto>.Fail("Payment Type Name is required...");
        if (name.Length > NameMax)
            return Result<SupplierPaymentTypeDto>.Fail($"Payment type name can be at most {NameMax} characters.");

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
            SetupSaveStatus.Saved => SetupRules.Saved(new SupplierPaymentTypeDto { Id = id, Name = name }, "Saved Successfully"),
            SetupSaveStatus.NameExists => Result<SupplierPaymentTypeDto>.Fail($"A payment type named \"{name}\" already exists."),
            _ => Result<SupplierPaymentTypeDto>.Fail("This payment type was not found. Reload the page and try again."),
        };
    }

    public async Task<Result> DeleteAsync(int id)
    {
        var name = await _types.GetNameAsync(id);
        if (name is null)
            return Result.Fail("This payment type was not found. Reload the page and try again.");

        var usage = await _types.GetUsageAsync(id);
        if (usage.Count > 0)
            return Result.Fail($"\"{name}\" is in use and can't be deleted: {SetupRules.UsageText(usage)}.");

        return await _types.DeleteAsync(id)
            ? Result.Success("Deleted Successfully")
            : Result.Fail("This payment type was not found. Reload the page and try again.");
    }
}
