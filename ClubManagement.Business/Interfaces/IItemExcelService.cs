using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

/// <summary>Item Setup > Excel upload: categories, kitchens, options, add-ons, items and item options from a workbook.</summary>
public interface IItemExcelService
{
    byte[] BuildTemplate();
    Task<Result<ItemExcelReadResponse>> ReadAsync(Stream content);
    Task<Result<ItemExcelUploadResultDto>> UploadAsync(Stream content, string? sheet, string userId);
}
