using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>
/// Back Office > Reports > Stock Report. Every report returns its rows with the company heading
/// (Company Setup name, address and logo); the page prints them as HTML.
/// </summary>
[Authorize(Policy = AppModules.BackOffice)]
public class StockReportsController : ApiControllerBase
{
    private readonly IStockReportService _reports;
    private readonly IKitchenIssueReportService _kitchenIssues;

    public StockReportsController(IStockReportService reports, IKitchenIssueReportService kitchenIssues)
    {
        _reports = reports;
        _kitchenIssues = kitchenIssues;
    }

    /// <summary>Groups, raw materials and kitchens for the filters: open to any stock report.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.RawMaterialStockReport,
        BackOfficeMenus.RawMaterialConsumptionReport, BackOfficeMenus.RawMaterialReceiveReport,
        BackOfficeMenus.RawMaterialDamageLostReport, BackOfficeMenus.RawMaterialReturnReport,
        BackOfficeMenus.PeriodicalStockReport, BackOfficeMenus.MemberWiseConsumptionReport,
        BackOfficeMenus.KitchenIssueReport)]
    public async Task<ActionResult<StockReportLookups>> Lookups() => Ok(await _reports.GetLookupsAsync());

    [HttpGet]
    [MenuPermission(BackOfficeMenus.KitchenIssueReport)]
    public async Task<IActionResult> KitchenIssueChallans([FromQuery] KitchenIssueChallansRequest request) =>
        ToAction(await _kitchenIssues.GetChallansAsync(request));

    [HttpGet]
    [MenuPermission(BackOfficeMenus.KitchenIssueReport)]
    public async Task<IActionResult> KitchenIssue([FromQuery] KitchenIssueReportRequest request) =>
        ToAction(await _kitchenIssues.GetAsync(request, CurrentUserName));

    /// <summary>Legacy FrmRawMaterialStockReport (R001): current stock lots of the warehouse and kitchens.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.RawMaterialStockReport)]
    public async Task<IActionResult> RawMaterialStock([FromQuery] RawMaterialStockReportRequest request) =>
        ToAction(await _reports.GetRawMaterialStockAsync(request, CurrentUserName));

    /// <summary>Legacy FrmRawMaterialConsumtionController (R002): raw materials used by the items sold in a period.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.RawMaterialConsumptionReport)]
    public async Task<IActionResult> RawMaterialConsumption([FromQuery] RawMaterialConsumptionReportRequest request) =>
        ToAction(await _reports.GetRawMaterialConsumptionAsync(request, CurrentUserName));

    /// <summary>Legacy ReceiveReportRestuarantController (R003): raw materials received from suppliers in a period.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.RawMaterialReceiveReport)]
    public async Task<IActionResult> RawMaterialReceive([FromQuery] RawMaterialReceiveReportRequest request) =>
        ToAction(await _reports.GetRawMaterialReceiveAsync(request, CurrentUserName));

    /// <summary>Legacy DamageLostReportRestuarantController (R004): raw materials written off as damaged or lost.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.RawMaterialDamageLostReport)]
    public async Task<IActionResult> DamageLost([FromQuery] DamageLostReportRequest request) =>
        ToAction(await _reports.GetDamageLostAsync(request, CurrentUserName));

    /// <summary>Legacy SupplierReturnReportController (R005): raw materials returned to suppliers.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.RawMaterialReturnReport)]
    public async Task<IActionResult> SupplierReturn([FromQuery] SupplierReturnReportRequest request) =>
        ToAction(await _reports.GetSupplierReturnsAsync(request, CurrentUserName));

    /// <summary>Legacy PeriodicalStockReportController (R026): opening, movement and closing for the warehouse or a kitchen.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.PeriodicalStockReport)]
    public async Task<IActionResult> PeriodicalStock([FromQuery] PeriodicalStockReportRequest request) =>
        ToAction(await _reports.GetPeriodicalStockAsync(request, CurrentUserName));

    private IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
