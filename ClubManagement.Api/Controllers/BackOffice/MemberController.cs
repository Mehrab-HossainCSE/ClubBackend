using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.Member)]
public class MemberController : ApiControllerBase
{
    private readonly IMemberService _members;
    public MemberController(IMemberService members) => _members = members;

    [HttpGet]
    public Task<MembersResponse> Members() => _members.GetMembersAsync();

    [HttpPost]
    public async Task<IActionResult> Save(SaveMemberRequest request) =>
        _result(await _members.SaveMemberAsync(request, CurrentUserId));

    private IActionResult _result(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}

[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.MemberTopupPayTypeChanged)]
public class MemberTopupPayTypeController : ApiControllerBase
{
    private readonly IMemberService _members;
    public MemberTopupPayTypeController(IMemberService members) => _members = members;

    [HttpGet]
    public async Task<ActionResult<List<MemberTopupDto>>> Topups(
        [FromQuery] string? memberId,
        [FromQuery] string? card,
        [FromQuery] DateTime from,
        [FromQuery] DateTime to) =>
        Ok(await _members.GetTopupsAsync(memberId, card, from == default ? DateTime.Today.AddDays(-30) : from,
            to == default ? DateTime.Today : to));

    [HttpGet]
    public async Task<ActionResult<List<SetupOptionDto>>> PaymentTypes() =>
        Ok(await _members.GetPaymentTypesAsync());

    [HttpPost]
    public async Task<IActionResult> Update(MemberTopupPayTypeRequest request)
    {
        var result = await _members.UpdateTopupPayTypeAsync(request);
        return result.Succeeded ? Ok(result) : BadRequest(result);
    }
}

[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.MemberPinChanged)]
public class MemberPinController : ApiControllerBase
{
    private readonly IMemberService _members;
    public MemberPinController(IMemberService members) => _members = members;

    [HttpPost]
    public async Task<IActionResult> Change(ChangeMemberPinRequest request)
    {
        var result = await _members.ChangePinAsync(request);
        return result.Succeeded ? Ok(result) : BadRequest(result);
    }
}
