using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Setup > Waiter Setup (legacy frmWaiterSetup).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.WaiterSetup)]
public class WaiterSetupController : ApiControllerBase
{
    private readonly IWaiterService _waiters;

    public WaiterSetupController(IWaiterService waiters)
    {
        _waiters = waiters;
    }

    [HttpGet]
    public async Task<ActionResult<WaitersResponse>> Waiters() => Ok(await _waiters.GetAsync(CurrentUserId, CurrentUserIsSuperUser));

    [HttpPost]
    public async Task<IActionResult> Save(SaveWaiterRequest request) => ToAction(await _waiters.SaveAsync(request));

    /// <summary>Only for users with delete permission; never 9999, and refused while bills or sale lines refer to the waiter.</summary>
    [HttpPost]
    public async Task<IActionResult> Delete(DeleteWaiterRequest request)
    {
        var result = await _waiters.DeleteAsync(request.Id, CurrentUserId, CurrentUserIsSuperUser);
        if (!result.Succeeded && result.Messages.FirstOrDefault() == "Permission Deny")
        {
            return StatusCode(StatusCodes.Status403Forbidden, result);
        }
        return ToAction(result);
    }

    private IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
