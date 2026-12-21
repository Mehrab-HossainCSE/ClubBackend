using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

/// <summary>Raw Material Group: the groups raw materials are kept in (Raw Material, Consumable Items...).</summary>
public interface IRawMaterialGroupService
{
    Task<List<RawMaterialGroupDto>> GetAsync();
    Task<Result<RawMaterialGroupDto>> SaveAsync(SaveRawMaterialGroupRequest request);
    Task<Result> DeleteAsync(int id);
}

/// <summary>Excel Upload: opening stock for the store and the kitchens from a sheet.</summary>
public interface IRawMaterialExcelService
{
    Task<RawMaterialExcelInfoDto> GetInfoAsync();
    Task<(byte[] Content, string FileName)> BuildTemplateAsync(string userId);
    Task<Result<ExcelReadResponse>> ReadAsync(Stream content);
    Task<Result<ExcelUploadResultDto>> PostWarehouseAsync(PostWarehouseUploadRequest request, string userId);
    Task<Result<ExcelUploadResultDto>> PostKitchenAsync(PostKitchenUploadRequest request, string userId);
}

/// <summary>Raw Material: what is bought, stocked and used in recipes.</summary>
public interface IRawMaterialService
{
    Task<RawMaterialsResponse> GetAsync();
    Task<Result<RawMaterialDto>> SaveAsync(SaveRawMaterialRequest request, string userId);
    Task<Result> DeleteAsync(int id);
}
