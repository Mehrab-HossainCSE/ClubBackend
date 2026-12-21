using ClubManagement.Models.FrontOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

/// <summary>Area, table, chair, member and menu lookups of the sales screen.</summary>
public interface IFrontOfficeService
{
    Task<AreaSelectionResponse> GetAreaSelectionAsync(string userId, string userName, bool isSuperUser = false);
    Task<List<TableDto>> GetTablesAsync(decimal areaId);
    Task<List<ChairDto>> GetChairsAsync(decimal tableId);
    Task<Result> ReleaseChairAsync(decimal chairId);
    Task<List<MemberDto>> FindMembersAsync(string card);
    Task<byte[]?> GetMemberPhotoAsync(string prvCusId);
    Task<Result<MenuResponse>> GetMenuAsync(int serviceChargeId);
    Task<byte[]?> GetItemImageAsync(string itemId);
    Task<byte[]?> GetCategoryImageAsync(string categoryId);
    Task<Result> MarkAttendanceAsync(string prvCusId);
}

/// <summary>Submit (Send KOT) of the complete order kept in the browser.</summary>
public interface IOrderService
{
    Task<Result<ValidateOrderResponse>> ValidateAsync(OrderRequest request);
    Task<Result<SubmitOrderResponse>> SubmitAsync(SubmitOrderRequest request, string userId);
}

/// <summary>Void and reprint (FrmVoidInvoice, FrmVoidUserPermission, ReprintInvoice).</summary>
public interface IVoidService
{
    Task<Result<VoidInvoiceResponse>> GetInvoiceAsync(string invoice);
    Task<Result<VoidResponse>> VoidAsync(VoidRequest request, string userId);
    Task<Result> PrintVoidAsync(string invoice);
    Task<Result<List<ReprintSearchItem>>> SearchReprintAsync(string userId, DateTime from, DateTime to, string? card, bool isSuperUser = false);
    Task<Result> ReprintAsync(string userId, ReprintRequest request, bool isSuperUser = false);
}
