using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

// The last Global Setup menus. Deletes are only for users with delete permission (403 otherwise).

/// <summary>Shared answers of the setup controllers below.</summary>
public abstract class SetupControllerBase : ApiControllerBase
{
    protected IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);

    protected IActionResult ToDeleteAction(Result result) =>
        !result.Succeeded && result.Messages.FirstOrDefault() == "Permission Deny"
            ? StatusCode(StatusCodes.Status403Forbidden, result)
            : ToAction(result);
}

/// <summary>Back Office > Setup > Area Setup (legacy frmAreaSetup).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.AreaSetup)]
public class AreaSetupController : SetupControllerBase
{
    private readonly IAreaService _areas;
    public AreaSetupController(IAreaService areas) => _areas = areas;

    [HttpGet]
    public async Task<ActionResult<AreasResponse>> Areas() => Ok(await _areas.GetAsync(CurrentUserId, CurrentUserIsSuperUser));

    [HttpPost]
    public async Task<IActionResult> Save(SaveAreaRequest request) => ToAction(await _areas.SaveAsync(request));

    /// <summary>Refused while tables or booked chairs belong to the area.</summary>
    [HttpPost]
    public async Task<IActionResult> Delete(DeleteByIdRequest request) =>
        ToDeleteAction(await _areas.DeleteAsync(request.Id, CurrentUserId, CurrentUserIsSuperUser));
}

/// <summary>Back Office > Setup > Table Setup (legacy frmTableSetup).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.TableSetup)]
public class TableSetupController : SetupControllerBase
{
    private readonly IDiningTableService _tables;
    public TableSetupController(IDiningTableService tables) => _tables = tables;

    [HttpGet]
    public async Task<ActionResult<DiningTablesResponse>> Tables() => Ok(await _tables.GetAsync(CurrentUserId, CurrentUserIsSuperUser));

    [HttpPost]
    public async Task<IActionResult> Save(SaveDiningTableRequest request) => ToAction(await _tables.SaveAsync(request));

    /// <summary>Deletes the table and its chairs; refused while a chair is booked.</summary>
    [HttpPost]
    public async Task<IActionResult> Delete(DeleteByIdRequest request) =>
        ToDeleteAction(await _tables.DeleteAsync(request.Id, CurrentUserId, CurrentUserIsSuperUser));
}

/// <summary>Back Office > Setup > Comments Setup (legacy FrmCookingInstruction).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.CommentsSetup)]
public class CommentsSetupController : SetupControllerBase
{
    private readonly ICommentService _comments;
    public CommentsSetupController(ICommentService comments) => _comments = comments;

    [HttpGet]
    public async Task<ActionResult<CommentsResponse>> Comments() => Ok(await _comments.GetAsync(CurrentUserId, CurrentUserIsSuperUser));

    [HttpPost]
    public async Task<IActionResult> Save(SaveCommentRequest request) => ToAction(await _comments.SaveAsync(request));

    [HttpPost]
    public async Task<IActionResult> Delete(DeleteByIdRequest request) =>
        ToDeleteAction(await _comments.DeleteAsync(request.Id, CurrentUserId, CurrentUserIsSuperUser));
}

/// <summary>Back Office > Setup > Service Charge (legacy frmServiceCharge).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.ServiceCharge)]
public class ServiceChargeSetupController : SetupControllerBase
{
    private readonly IServiceChargeService _charges;
    public ServiceChargeSetupController(IServiceChargeService charges) => _charges = charges;

    [HttpGet]
    public async Task<ActionResult<ServiceChargesResponse>> Charges() => Ok(await _charges.GetAsync(CurrentUserId, CurrentUserIsSuperUser));

    [HttpPost]
    public async Task<IActionResult> Save(SaveServiceChargeRequest request) => ToAction(await _charges.SaveAsync(request, CurrentUserId));

    /// <summary>Never Dine In or Take Away; refused while bills use the type.</summary>
    [HttpPost]
    public async Task<IActionResult> Delete(DeleteByIdRequest request) =>
        ToDeleteAction(await _charges.DeleteAsync(request.Id, CurrentUserId, CurrentUserIsSuperUser));
}

/// <summary>Back Office > Setup > Void Reason (legacy frmVoidReason).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.VoidReason)]
public class VoidReasonSetupController : SetupControllerBase
{
    private readonly IVoidReasonSetupService _reasons;
    public VoidReasonSetupController(IVoidReasonSetupService reasons) => _reasons = reasons;

    [HttpGet]
    public async Task<ActionResult<VoidReasonsResponse>> Reasons() => Ok(await _reasons.GetAsync(CurrentUserId, CurrentUserIsSuperUser));

    [HttpPost]
    public async Task<IActionResult> Save(SaveVoidReasonRequest request) => ToAction(await _reasons.SaveAsync(request, CurrentUserId));

    [HttpPost]
    public async Task<IActionResult> Delete(DeleteByIdRequest request) =>
        ToDeleteAction(await _reasons.DeleteAsync(request.Id, CurrentUserId, CurrentUserIsSuperUser));
}

/// <summary>Back Office > Setup > QB Accounts Setup (legacy frmSorolOrQuickBook: QuickBooks or SOROL accounts).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.QbAccountsSetup)]
public class QbAccountsSetupController : SetupControllerBase
{
    private readonly IAccountsSetupService _accounts;
    public QbAccountsSetupController(IAccountsSetupService accounts) => _accounts = accounts;

    /// <summary>system: QuickBooks or Sorol.</summary>
    [HttpGet]
    public async Task<IActionResult> Accounts([FromQuery] AccountsSystem system = AccountsSystem.QuickBooks) =>
        Enum.IsDefined(system)
            ? Ok(await _accounts.GetAsync(system))
            : BadRequest(Result.Fail("Choose QuickBooks or SOROL."));

    [HttpPost]
    public async Task<IActionResult> Save(AccountsSetupDto request) => ToAction(await _accounts.SaveAsync(request));
}
