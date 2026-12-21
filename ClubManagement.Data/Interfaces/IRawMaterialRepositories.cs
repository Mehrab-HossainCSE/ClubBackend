using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>RawMeterialGroup (legacy RawMeterialGroupManagement).</summary>
public interface IRawMaterialGroupRepository
{
    Task<List<RawMaterialGroupDto>> GetAllAsync();
    Task<(SetupSaveStatus Status, int Id, string Code)> InsertAsync(string name);
    Task<SetupSaveStatus> UpdateAsync(int id, string name);
    Task<string?> GetNameAsync(int id);
    Task<List<UsageCount>> GetUsageAsync(int id);
    Task<bool> DeleteAsync(int id);
}

/// <summary>RawMeterial (legacy FrmRawMeterialEntry / RawMeterialRepository).</summary>
public interface IRawMaterialRepository
{
    Task<List<RawMaterialDto>> GetAllAsync();
    Task<List<SetupOptionDto>> GetGroupsAsync();
    Task<List<SetupOptionDto>> GetUnitsAsync();

    /// <summary>Id 0 inserts. On update the stored conversion rate is kept and recipe CPU is worked out from it.</summary>
    Task<(RawMaterialSaveStatus Status, RawMaterialDto? Saved)> SaveAsync(RawMaterialDto rawMaterial, string userId);
    Task<string?> GetNameAsync(int id);
    Task<List<UsageCount>> GetUsageAsync(int id);
    Task<bool> DeleteAsync(int id);
}
