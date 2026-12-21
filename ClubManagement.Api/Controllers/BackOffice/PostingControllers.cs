using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Member > Member Topup and the dashboard's Topup tile (legacy frmCustomerTopUp, M003).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.MemberTopup)]
public class MemberTopupController : ApiControllerBase
{
    private readonly IMemberTopupService _topup;
    private readonly IMemberService _members;

    public MemberTopupController(IMemberTopupService topup, IMemberService members)
    {
        _topup = topup;
        _members = members;
    }

    [HttpGet]
    public Task<MemberTopupInitDto> Init() => _topup.GetInitAsync();

    /// <summary>Kept for Member Topup Paytype changed, which reads the payment types here.</summary>
    [HttpGet]
    public async Task<ActionResult<List<SetupOptionDto>>> PaymentTypes() => Ok(await _members.GetPaymentTypesAsync());

    [HttpGet]
    public async Task<IActionResult> Find([FromQuery] string? card) => Respond(await _topup.FindAsync(card));

    [HttpGet]
    public async Task<IActionResult> Member([FromQuery] string? id) => Respond(await _topup.GetMemberAsync(id));

    [HttpPost]
    public async Task<IActionResult> Save(SaveMemberTopupRequest request) => Respond(await _topup.SaveAsync(request, CurrentUserId));

    private IActionResult Respond(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}

/// <summary>
/// Day Close &amp; Account Posting (legacy frmSorolBookPosting): the dashboard's Day Close tile and the
/// "Quick Book Posting &amp; Day Closing" menu (M009), whose permission it carries as legacy did.
/// </summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.QuickBookPosting)]
public class DayCloseController : ApiControllerBase
{
    private readonly IDayCloseService _dayClose;

    public DayCloseController(IDayCloseService dayClose) => _dayClose = dayClose;

    [HttpGet]
    public async Task<IActionResult> Load([FromQuery] DateTime? date) => Respond(await _dayClose.LoadAsync(date));

    [HttpPost]
    public async Task<IActionResult> Post(DayClosePostRequest request) => Respond(await _dayClose.PostAsync(request.Date, CurrentUserId));

    private IActionResult Respond(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
