using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>Kitchen Display reads and status changes (legacy KOTProcessingRepository).</summary>
public interface IKitchenDisplayRepository
{
    /// <summary>UsersSM.KitchenId when it is set (> 0).</summary>
    Task<int?> GetUserKitchenAsync(string userId);
    Task<List<LookupDto>> GetKitchensAsync();

    /// <summary>Open KOTs (NEW, PROCESSING, COMPLETE) served yesterday or today, with their lines that belong to the kitchen.</summary>
    Task<(List<KotRow> Kots, List<KotLineRow> Lines)> GetOpenKotsAsync(int kitchenId, DateTime today);
    Task<List<KotHeaderRow>> GetHeadersAsync(IReadOnlyCollection<string> invoices);
    Task<List<MemberNameRow>> GetMembersAsync(IReadOnlyCollection<string> prvCusIds);

    /// <summary>KOTProcessing.KOTStatus of one KOT, or null when there is no such KOT.</summary>
    Task<string?> GetKotStatusAsync(string kot);

    /// <summary>Moves the KOT from one status to the next and writes KOTProcessingHistory, in one transaction.</summary>
    Task<KotAdvanceStatus> AdvanceAsync(string kot, string fromStatus, string toStatus, int kitchenId, string userId);

    /// <summary>The invoice of the KOT's sale lines in this kitchen, or null.</summary>
    Task<string?> GetKotInvoiceAsync(string kot, int kitchenId);

    /// <summary>Unvoided lines of the invoice that belong to the kitchen (legacy SelectForVoidFromKitchen).</summary>
    Task<List<KitchenVoidLineRow>> GetVoidLinesAsync(string invoice, int kitchenId);
}

/// <summary>Item Order Hold: Items.IsActive.</summary>
public interface IItemOrderHoldRepository
{
    Task<List<ItemHoldDto>> GetItemsAsync();

    /// <summary>Writes every change in one transaction. Returns the ids that were not found (nothing is written then).</summary>
    Task<List<string>> SaveAsync(IReadOnlyList<ItemHoldChange> changes);
}
