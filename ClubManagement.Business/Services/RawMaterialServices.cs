using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Raw Material Group: legacy RawMeterialGroupManagement (same messages). Legacy shows Delete to every user of
/// the page, so no delete permission is checked. Added on the web: unique names, and a group that raw materials
/// use is not deleted (the database's foreign key refused it anyway, with an unhandled error).
/// </summary>
public class RawMaterialGroupService : IRawMaterialGroupService
{
    private const int NameMax = 50;

    private readonly IRawMaterialGroupRepository _groups;

    public RawMaterialGroupService(IRawMaterialGroupRepository groups)
    {
        _groups = groups;
    }

    public Task<List<RawMaterialGroupDto>> GetAsync() => _groups.GetAllAsync();

    public async Task<Result<RawMaterialGroupDto>> SaveAsync(SaveRawMaterialGroupRequest request)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
            return Result<RawMaterialGroupDto>.Fail("Enter Group Name first....");
        if (name.Length > NameMax)
            return Result<RawMaterialGroupDto>.Fail($"Group name can be at most {NameMax} characters.");

        SetupSaveStatus status;
        var group = new RawMaterialGroupDto { Name = name };
        if (request.Id is > 0)
        {
            group.Id = request.Id.Value;
            status = await _groups.UpdateAsync(group.Id, name);
        }
        else
        {
            (status, group.Id, group.Code) = await _groups.InsertAsync(name);
        }

        return status switch
        {
            SetupSaveStatus.Saved => SetupRules.Saved(group, "Raw Meterial Group Saved Successfully..."),
            SetupSaveStatus.NameExists => Result<RawMaterialGroupDto>.Fail($"A group named \"{name}\" already exists."),
            _ => Result<RawMaterialGroupDto>.Fail("This group was not found. Reload the page and try again."),
        };
    }

    public async Task<Result> DeleteAsync(int id)
    {
        var name = await _groups.GetNameAsync(id);
        if (name is null)
            return Result.Fail("This group was not found. Reload the page and try again.");

        var usage = await _groups.GetUsageAsync(id);
        if (usage.Count > 0)
            return Result.Fail($"\"{name.Trim()}\" is in use and can't be deleted: {SetupRules.UsageText(usage)}.");

        return await _groups.DeleteAsync(id)
            ? Result.Success("Raw Meterial Group delete Successfully...")
            : Result.Fail("This group was not found. Reload the page and try again.");
    }
}

/// <summary>
/// Raw Material: legacy FrmRawMeterialEntry (same required fields, order and messages). Recipe CPU is worked out
/// here as CPU / conversion rate, as legacy's form did; the conversion rate is fixed once a raw material is saved.
/// Delete is open to every user of the page, as legacy; a raw material that recipes, stock, purchase or sale
/// records refer to is not deleted.
/// </summary>
public class RawMaterialService : IRawMaterialService
{
    private const int NameMax = 80;   // RawMeterial.Name
    private const int UserMax = 50;   // RawMeterial.CreateBy / UpdateBy

    private readonly IRawMaterialRepository _rawMaterials;

    public RawMaterialService(IRawMaterialRepository rawMaterials)
    {
        _rawMaterials = rawMaterials;
    }

    public async Task<RawMaterialsResponse> GetAsync() => new()
    {
        RawMaterials = await _rawMaterials.GetAllAsync(),
        Groups = await _rawMaterials.GetGroupsAsync(),
        Units = await _rawMaterials.GetUnitsAsync(),
    };

    public async Task<Result<RawMaterialDto>> SaveAsync(SaveRawMaterialRequest request, string userId)
    {
        var isNew = request.Id is not > 0;

        // Legacy order: group, unit, name, reorder level, cost per unit, recipe cost, recipe unit.
        if (request.GroupId is not > 0)
            return Result<RawMaterialDto>.Fail("Group is required");
        if (request.UnitTypeId is not > 0)
            return Result<RawMaterialDto>.Fail("Unit is required");
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
            return Result<RawMaterialDto>.Fail("Name is required");
        if (name.Length > NameMax)
            return Result<RawMaterialDto>.Fail($"Name can be at most {NameMax} characters.");

        if (request.Rol is not { } rol)
            return Result<RawMaterialDto>.Fail("Reorder level is required");
        var problem = CheckAmount(rol, RawMaterialRules.AmountMax, "Reorder level", allowZero: true);
        if (problem is not null)
            return Result<RawMaterialDto>.Fail(problem);

        if (request.Cpu is not { } cpu)
            return Result<RawMaterialDto>.Fail("Cost per unit is required");
        problem = CheckAmount(cpu, RawMaterialRules.AmountMax, "Cost per unit", allowZero: false);
        if (problem is not null)
            return Result<RawMaterialDto>.Fail(problem);

        // Legacy refused a recipe CPU of 0, which comes from a missing conversion rate. Only read when adding.
        var conversionRate = 0m;
        if (isNew)
        {
            if (request.ConversionRate is not { } rate)
                return Result<RawMaterialDto>.Fail("Conversion rate is required");
            problem = CheckAmount(rate, RawMaterialRules.ConversionRateMax, "Conversion rate", allowZero: false);
            if (problem is not null)
                return Result<RawMaterialDto>.Fail(problem);
            conversionRate = rate;
        }

        if (request.RecipeUnitTypeId is not > 0)
            return Result<RawMaterialDto>.Fail("Receipe Unit is required");

        var rawMaterial = new RawMaterialDto
        {
            Id = isNew ? 0 : request.Id!.Value,
            Name = name,
            GroupId = request.GroupId.Value,
            UnitTypeId = request.UnitTypeId.Value,
            Cpu = cpu,
            Rol = rol,
            ConversionRate = conversionRate,
            RecipeUnitTypeId = request.RecipeUnitTypeId.Value,
        };

        var (status, saved) = await _rawMaterials.SaveAsync(rawMaterial, SetupRules.FitUser(userId, UserMax));
        return status switch
        {
            RawMaterialSaveStatus.Saved => SetupRules.Saved(saved!, "Saved Successfully"),
            RawMaterialSaveStatus.NameExists => Result<RawMaterialDto>.Fail($"A raw material named \"{name}\" already exists."),
            RawMaterialSaveStatus.GroupNotFound => Result<RawMaterialDto>.Fail("The selected group no longer exists. Reload the page and choose another."),
            RawMaterialSaveStatus.UnitNotFound => Result<RawMaterialDto>.Fail("The selected unit no longer exists. Reload the page and choose another."),
            RawMaterialSaveStatus.RecipeUnitNotFound => Result<RawMaterialDto>.Fail("The selected recipe unit no longer exists. Reload the page and choose another."),
            _ => Result<RawMaterialDto>.Fail("This raw material was not found. Reload the page and try again."),
        };
    }

    public async Task<Result> DeleteAsync(int id)
    {
        var name = await _rawMaterials.GetNameAsync(id);
        if (name is null)
            return Result.Fail("This raw material was not found. Reload the page and try again.");

        var usage = await _rawMaterials.GetUsageAsync(id);
        if (usage.Count > 0)
            return Result.Fail($"\"{name.Trim()}\" is in use and can't be deleted: {SetupRules.UsageText(usage)}.");

        return await _rawMaterials.DeleteAsync(id)
            ? Result.Success("Deleted Successfully")
            : Result.Fail("This raw material was not found. Reload the page and try again.");
    }

    /// <summary>A money value within range with at most 4 decimals; null when valid.</summary>
    private static string? CheckAmount(decimal value, decimal max, string label, bool allowZero)
    {
        if (value < 0 || value > max)
            return $"{label} must be from 0 to {max:#,0}.";
        if (!allowZero && value == 0)
            return $"{label} must be more than 0.";
        if (decimal.Round(value, RawMaterialRules.Decimals) != value)
            return $"{label} can have at most {RawMaterialRules.Decimals} decimal places.";
        return null;
    }
}
