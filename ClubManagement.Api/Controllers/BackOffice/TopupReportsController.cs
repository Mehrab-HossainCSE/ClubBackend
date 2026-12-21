using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.TopupReport)]
public sealed class TopupReportsController : ApiControllerBase
{
    private readonly ITopupReportService _reports;

    public TopupReportsController(ITopupReportService reports) => _reports = reports;

    [HttpGet]
    public async Task<ActionResult<List<TopupReportUserDto>>> Users() => Ok(await _reports.GetUsersAsync());

    [HttpGet]
    public async Task<IActionResult> Details([FromQuery] TopupReportRequest request) =>
        ToAction(await _reports.GetDetailsAsync(request, CurrentUserName));

    [HttpGet]
    public async Task<IActionResult> Refunds([FromQuery] TopupReportRequest request) =>
        ToAction(await _reports.GetRefundsAsync(request, CurrentUserName));

    [HttpGet]
    public async Task<IActionResult> Summary([FromQuery] TopupReportRequest request) =>
        ToAction(await _reports.GetSummaryAsync(request, CurrentUserName));

    [HttpGet]
    public async Task<IActionResult> CashCard([FromQuery] TopupReportRequest request) =>
        ToAction(await _reports.GetCashCardAsync(request, CurrentUserName));

    private IActionResult ToAction(ClubManagement.Models.Responses.Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
