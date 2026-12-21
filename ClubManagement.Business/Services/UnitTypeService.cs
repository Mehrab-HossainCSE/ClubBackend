using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Unit Type: legacy UnitTypeManagement (same messages). Legacy shows Delete to every user of the page,
/// so no delete permission is checked here. Added on the web: unique names, and a unit still in use is not deleted.
/// </summary>
public class UnitTypeService : IUnitTypeService
{
    private const int NameMax = 50;

    private readonly IUnitTypeRepository _units;

    public UnitTypeService(IUnitTypeRepository units)
    {
        _units = units;
    }

    public Task<List<UnitTypeDto>> GetAsync() => _units.GetAllAsync();

    public async Task<Result<UnitTypeDto>> SaveAsync(SaveUnitTypeRequest request)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
            return Result<UnitTypeDto>.Fail("Enter Unit Name first....");
        if (name.Length > NameMax)
            return Result<UnitTypeDto>.Fail($"Unit name can be at most {NameMax} characters.");

        SetupSaveStatus status;
        int id;
        if (request.Id is > 0)
        {
            id = request.Id.Value;
            status = await _units.UpdateAsync(id, name);
        }
        else
        {
            (status, id) = await _units.InsertAsync(name);
        }

        if (status == SetupSaveStatus.Saved)
        {
            var result = Result<UnitTypeDto>.Success(new UnitTypeDto { Id = id, Name = name });
            result.Messages.Add("Unit Name Inserted Successfully...");
            return result;
        }
        return status == SetupSaveStatus.NameExists
            ? Result<UnitTypeDto>.Fail($"A unit named \"{name}\" already exists.")
            : Result<UnitTypeDto>.Fail("This unit was not found. Reload the page and try again.");
    }

    public async Task<Result> DeleteAsync(int id)
    {
        var name = await _units.GetNameAsync(id);
        if (name is null)
            return Result.Fail("This unit was not found. Reload the page and try again.");

        var usage = await _units.GetUsageAsync(id);
        if (usage.Count > 0)
            return Result.Fail($"\"{name}\" is in use and can't be deleted: {string.Join(", ", usage.Select(u => $"{u.Count} {u.Label}"))}.");

        return await _units.DeleteAsync(id)
            ? Result.Success("Unit Name deleted Successfully...")
            : Result.Fail("This unit was not found. Reload the page and try again.");
    }
}
