using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>Item Setup > Excel upload (legacy frmExcelDataUpload): reads what exists and inserts the sheets' rows.</summary>
public interface IItemExcelRepository
{
    Task<ItemExcelContext> GetContextAsync();

    // Each insert runs in one transaction: every row is saved, or none.
    Task InsertCategoriesAsync(IReadOnlyList<ExcelCategoryLine> lines);
    Task InsertKitchensAsync(IReadOnlyList<ExcelKitchenLine> lines, string userId);
    Task InsertOptionsAsync(IReadOnlyList<ExcelOptionLine> lines, string userId);
    Task InsertAddonsAsync(IReadOnlyList<ExcelAddonLine> lines, string userId);
    Task InsertItemsAsync(IReadOnlyList<ExcelItemLine> lines, string userId);
    Task InsertItemOptionsAsync(IReadOnlyList<ExcelItemOptionLine> lines, string userId);
}
