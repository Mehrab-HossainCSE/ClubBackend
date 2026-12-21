using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>Opening stock from a sheet (legacy frmRawMaterialExcelDataUpload).</summary>
public interface IRawMaterialExcelRepository
{
    Task<bool> TracksExpiryAsync();
    Task<List<SetupOptionDto>> GetSuppliersAsync();
    Task<List<SetupOptionDto>> GetKitchensAsync();
    Task<List<ExcelRawMaterialDto>> GetRawMaterialsAsync();

    /// <summary>EntryDate of the last warehouse and kitchen Excel upload; null when there was none.</summary>
    Task<(DateTime? Warehouse, DateTime? Kitchen)> GetLastUploadsAsync();

    /// <summary>
    /// One receiving challan for the lines plus the store's stock, in one transaction.
    /// NotFound when the supplier no longer exists (nothing is written).
    /// </summary>
    Task<(bool SupplierFound, string ChallanNo)> PostWarehouseAsync(int supplierId, IReadOnlyList<ExcelStockLine> lines, string userId);

    /// <summary>
    /// One kitchen issue challan for the lines, taken from the store's stock, in one transaction.
    /// When the store is short of any raw material nothing is written and the shortages are returned.
    /// </summary>
    Task<(string ChallanNo, List<KitchenShortage> Shortages)> PostKitchenAsync(IReadOnlyList<ExcelStockLine> lines, string userId);
}
