using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>
/// Back Office > Reports > Stock Report > Member Wise Consumption Report (legacy FrmMemberWiseConsumptionController, R033).
/// Group, raw material and kitchen filters come from StockReports/Lookups (open to this menu).
/// </summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.MemberWiseConsumptionReport)]
public class MemberConsumptionReportsController : ApiControllerBase
{
    private readonly IMemberConsumptionReportService _reports;

    public MemberConsumptionReportsController(IMemberConsumptionReportService reports)
    {
        _reports = reports;
    }

    /// <summary>Master members for the member filter (legacy CLHelper.SelectAllMasterMember).</summary>
    [HttpGet]
    public async Task<ActionResult<List<MemberConsumptionReportMember>>> Members() => Ok(await _reports.GetMembersAsync());

    /// <summary>Raw materials used by the items one master member (or all) bought in a period.</summary>
    [HttpGet]
    public async Task<IActionResult> Report([FromQuery] MemberConsumptionReportRequest request) =>
        ToAction(await _reports.GetReportAsync(request, CurrentUserName));

    private IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
