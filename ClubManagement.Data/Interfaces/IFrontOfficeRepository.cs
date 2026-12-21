using ClubManagement.Models.FrontOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>Read and small write operations of the Front Office that do not need the order transaction.</summary>
public interface IFrontOfficeRepository
{
    Task<WaiterRow?> FindWaiterByLoginAsync(string logInName);
    Task<WaiterRow?> FindActiveWaiterAsync(string logInName, string password);
    Task<WaiterRow?> FindWaiterByIdAsync(string waiterId);
    Task<WaiterRow?> FindActiveWaiterByLoginAsync(string logInName);
    Task<List<AreaDto>> GetAreasAsync();
    Task<List<ServiceTypeDto>> GetServiceTypesAsync();
    Task<List<TableRow>> GetTablesAsync(decimal areaId);
    Task<List<ChairRow>> GetChairsAsync(decimal tableId);
    Task<bool> ReleaseChairAsync(decimal chairId);
    Task BookChairsAsync(decimal areaId, decimal tableId, IEnumerable<decimal> chairIds, string memberCardNo, DateTime now);

    Task<List<MemberRow>> FindMembersAsync(string card, DateTime today);
    Task<MemberRow?> GetActiveMemberAsync(string prvCusId);
    Task<decimal> GetBalanceAsync(string prvCusId);
    Task<decimal> GetTodaysSaleAsync(string prvCusId);
    Task<byte[]?> GetMemberPhotoAsync(string prvCusId);
    Task<bool> IsPinValidAsync(string cardNo, string pinHash);

    Task<List<MenuCategory>> GetCategoriesAsync();
    Task<List<ItemRow>> GetActiveItemsAsync();
    Task<List<OptionGroupRow>> GetOptionGroupsAsync();
    Task<List<ItemOptionRow>> GetItemOptionsAsync();
    Task<List<OptionRow>> GetOptionsAsync();
    Task<List<AddonRow>> GetAddonsAsync();
    Task<List<CookInstructionDto>> GetInstructionsAsync();
    Task<List<KitchenDto>> GetKitchensAsync();
    Task<SoftwareConfigRow?> GetSoftwareConfigAsync();
    Task<decimal> GetGlobalServiceChargePercentAsync();
    Task<byte[]?> GetItemImageAsync(string itemId);
    Task<byte[]?> GetCategoryImageAsync(string categoryId);

    Task<bool> DayCloseExistsAsync(DateTime date);
    Task<bool> HasAttendanceAsync(string cardNo, DateTime date);
    Task InsertAttendanceAsync(string cardNo, DateTime now);

    Task<List<SaleLineRow>> GetSaleLinesForVoidAsync(string invoice);
    Task<List<VoidReasonDto>> GetVoidReasonsAsync();
    Task<bool> IsVoidedAsync(string invoice);
    Task MarkVoidInvoiceForPrintAsync(string invoice);
    Task<List<ReprintSearchItem>> SearchInvoicesForReprintAsync(DateTime from, DateTime to, string card);
    Task<int> QueueReprintAsync(string invoice, ReprintType type);
}
