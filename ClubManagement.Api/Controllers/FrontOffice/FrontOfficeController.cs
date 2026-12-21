using ClubManagement.Business.Interfaces;
using ClubManagement.Models.Common;
using ClubManagement.Models.FrontOffice;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.FrontOffice;

/// <summary>
/// Front Office sales screen (legacy SalesNewMenuUI and its dialogs).
/// Only tokens issued for the FrontOffice module can call these endpoints; the waiter is always the token's user.
/// Failures return 400 with a Result whose message is the desktop's message.
/// </summary>
[Authorize(Policy = AppModules.FrontOffice)]
public class FrontOfficeController : ApiControllerBase
{
    private readonly IFrontOfficeService _frontOffice;
    private readonly IOrderService _orders;
    private readonly IVoidService _voids;

    public FrontOfficeController(IFrontOfficeService frontOffice, IOrderService orders, IVoidService voids)
    {
        _frontOffice = frontOffice;
        _orders = orders;
        _voids = voids;
    }

    [HttpGet]
    public ActionResult<DashboardResponse> Dashboard()
    {
        return Ok(new DashboardResponse
        {
            UserId = CurrentUserId,
            UserName = CurrentUserName,
            Module = CurrentModule,
            ServerDate = DateTime.Now
        });
    }

    // ---------- area, table, chair, member ----------

    [HttpGet]
    public async Task<ActionResult<AreaSelectionResponse>> AreaSelection() =>
        Ok(await _frontOffice.GetAreaSelectionAsync(CurrentUserId, CurrentUserName, CurrentUserIsSuperUser));

    [HttpGet]
    public async Task<ActionResult<List<TableDto>>> Tables([FromQuery] decimal areaId) =>
        Ok(await _frontOffice.GetTablesAsync(areaId));

    [HttpGet]
    public async Task<ActionResult<List<ChairDto>>> Chairs([FromQuery] decimal tableId) =>
        Ok(await _frontOffice.GetChairsAsync(tableId));

    [HttpPost]
    public async Task<IActionResult> ReleaseChair(ReleaseChairRequest request) =>
        ToAction(await _frontOffice.ReleaseChairAsync(request.ChairId));

    [HttpGet]
    public async Task<ActionResult<List<MemberDto>>> Members([FromQuery] string card) =>
        Ok(await _frontOffice.FindMembersAsync(card ?? string.Empty));

    [HttpGet]
    public async Task<IActionResult> MemberPhoto([FromQuery] string prvCusId) =>
        ImageResult(await _frontOffice.GetMemberPhotoAsync(prvCusId), cache: false);

    // ---------- menu ----------

    [HttpGet]
    public async Task<IActionResult> Menu([FromQuery] int serviceChargeId) =>
        ToAction(await _frontOffice.GetMenuAsync(serviceChargeId));

    [HttpGet]
    public async Task<IActionResult> ItemImage([FromQuery] string itemId) =>
        ImageResult(await _frontOffice.GetItemImageAsync(itemId), cache: true);

    [HttpGet]
    public async Task<IActionResult> CategoryImage([FromQuery] string categoryId) =>
        ImageResult(await _frontOffice.GetCategoryImageAsync(categoryId), cache: true);

    // ---------- order ----------

    [HttpPost]
    public async Task<IActionResult> ValidateOrder(OrderRequest request) =>
        ToAction(await _orders.ValidateAsync(request));

    [HttpPost]
    public async Task<IActionResult> MarkAttendance(AttendanceRequest request) =>
        ToAction(await _frontOffice.MarkAttendanceAsync(request.PrvCusID));

    [HttpPost]
    public async Task<IActionResult> SubmitOrder(SubmitOrderRequest request) =>
        ToAction(await _orders.SubmitAsync(request, CurrentUserId));

    // ---------- void, reprint ----------

    [HttpGet]
    public async Task<IActionResult> VoidInvoice([FromQuery] string invoice) =>
        ToAction(await _voids.GetInvoiceAsync(invoice ?? string.Empty));

    [HttpPost]
    public async Task<IActionResult> Void(VoidRequest request) =>
        ToAction(await _voids.VoidAsync(request, CurrentUserId));

    [HttpPost]
    public async Task<IActionResult> PrintVoid(InvoiceRequest request) =>
        ToAction(await _voids.PrintVoidAsync(request.Invoice));

    [HttpGet]
    public async Task<IActionResult> ReprintInvoices([FromQuery] DateTime from, [FromQuery] DateTime to, [FromQuery] string? card) =>
        ToAction(await _voids.SearchReprintAsync(CurrentUserId, from, to, card, CurrentUserIsSuperUser));

    [HttpPost]
    public async Task<IActionResult> Reprint(ReprintRequest request) =>
        ToAction(await _voids.ReprintAsync(CurrentUserId, request, CurrentUserIsSuperUser));

    // ---------- helpers ----------

    private IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);

    private IActionResult ImageResult(byte[]? bytes, bool cache)
    {
        if (bytes == null || bytes.Length == 0) return NotFound();
        if (cache) Response.Headers.CacheControl = "private, max-age=3600";
        return File(bytes, SniffImageType(bytes));
    }

    private static string SniffImageType(byte[] b)
    {
        if (b.Length > 3 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return "image/png";
        if (b.Length > 2 && b[0] == 0xFF && b[1] == 0xD8) return "image/jpeg";
        if (b.Length > 2 && b[0] == 0x47 && b[1] == 0x49 && b[2] == 0x46) return "image/gif";
        if (b.Length > 1 && b[0] == 0x42 && b[1] == 0x4D) return "image/bmp";
        return "application/octet-stream";
    }
}
