using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Kitchen > Kitchen Display (legacy frmKitchenDisplay).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.KitchenDisplay)]
public class KitchenDisplayController : ApiControllerBase
{
    private readonly IKitchenDisplayService _kitchen;

    public KitchenDisplayController(IKitchenDisplayService kitchen)
    {
        _kitchen = kitchen;
    }

    /// <summary>Open KOTs of the user's kitchen (admins may pass another kitchenId).</summary>
    [HttpGet]
    public async Task<IActionResult> Orders([FromQuery] int? kitchenId) =>
        KitchenResults.ToAction(this, await _kitchen.GetAsync(kitchenId, CurrentUserId, CurrentUserIsSuperUser));

    [HttpPost]
    public async Task<IActionResult> Advance(AdvanceKotRequest request) =>
        KitchenResults.ToAction(this, await _kitchen.AdvanceAsync(request, CurrentUserId, CurrentUserIsSuperUser));

    [HttpGet]
    public async Task<IActionResult> VoidLines([FromQuery] string kot, [FromQuery] int? kitchenId) =>
        KitchenResults.ToAction(this, await _kitchen.GetVoidLinesAsync(kot ?? string.Empty, kitchenId, CurrentUserId, CurrentUserIsSuperUser));

    /// <summary>Modify (ticked item lines) or Reject (every item line of the kitchen), while the KOT is new.</summary>
    [HttpPost]
    public async Task<IActionResult> Void(KitchenVoidRequest request) =>
        KitchenResults.ToAction(this, await _kitchen.VoidAsync(request, CurrentUserId, CurrentUserIsSuperUser));
}

/// <summary>Back Office > Kitchen > Item Order Hold (legacy frmItemOrderHold).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.ItemOrderHold)]
public class ItemOrderHoldController : ApiControllerBase
{
    private readonly IItemOrderHoldService _items;

    public ItemOrderHoldController(IItemOrderHoldService items)
    {
        _items = items;
    }

    [HttpGet]
    public async Task<ActionResult<List<ItemHoldDto>>> Items() => Ok(await _items.GetAsync());

    [HttpPost]
    public async Task<IActionResult> Save(SaveItemHoldRequest request) => KitchenResults.ToAction(this, await _items.SaveAsync(request));
}

internal static class KitchenResults
{
    /// <summary>200 on success, 403 for "Permission Deny", otherwise 400 with the message.</summary>
    public static IActionResult ToAction(ControllerBase controller, Result result)
    {
        if (result.Succeeded)
            return controller.Ok(result);
        if (result.Messages.FirstOrDefault() == "Permission Deny")
            return controller.StatusCode(StatusCodes.Status403Forbidden, result);
        return controller.BadRequest(result);
    }
}
