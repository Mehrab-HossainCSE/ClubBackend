using ClubManagement.Models.FrontOffice;

namespace ClubManagement.Data.Interfaces;

public interface IFrontOfficeTransactionFactory
{
    /// <summary>Opens a connection and starts the transaction one Send KOT or one Void runs in.</summary>
    Task<IFrontOfficeTransaction> BeginAsync();
}

/// <summary>
/// One SQL transaction. The legacy desktop sends its whole statement list through
/// SQLExecution.ExecuteQuery(List), which runs it in one transaction; this is the same unit.
/// Nothing is written until Commit; disposing without Commit rolls back.
/// </summary>
public interface IFrontOfficeTransaction : IDisposable
{
    /// <summary>
    /// Serializes invoice numbering between web submits (sp_getapplock, released at commit or rollback).
    /// The legacy reads MAX(Invoice) without a lock.
    /// </summary>
    Task AcquireLockAsync(string resource);

    // reads
    Task<(string? OrderNo, string? Type)> CreateOrderNoAsync(string userId, string prefix, string prvCusId);
    Task<string?> GetMaxSaleInvoiceAsync();
    Task<string?> GetMaxVoidInvoiceAsync(string shopId);
    Task<decimal> GetBalanceAsync(string prvCusId);
    Task<ItemLookupRow?> FindItemAsync(string itemId);
    Task<OptionLookupRow?> FindOptionAsync(string optionsId);
    Task<AddonLookupRow?> FindAddonAsync(string addonsId);
    Task<List<RecipeRow>> GetItemRecipesAsync(string itemId);
    Task<List<RecipeRow>> GetOptionRecipesAsync(string optionsId);
    Task<List<RecipeRow>> GetAddonRecipesAsync(string addonsId);
    Task<List<KitchenStockRow>> GetKitchenStockAsync(int rawMaterialId, string department);
    Task<string?> GetRawMaterialNameAsync(int rawMaterialId);
    Task<List<PrepProductionRow>> GetPrepProductionAsync(string itemId);
    /// <summary>SoftwareConfiguration.IsRawMaterialExpire.</summary>
    Task<bool> IsRawMaterialExpireAsync();

    // writes
    Task WriteOrderAsync(OrderWritePlan plan);
    Task WriteVoidAsync(string invoice, string creditInvoice, List<VoidLineWrite> lines, string counterId, string userId, string reason);

    void Commit();
}
