using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Settings > User Setup (legacy User Management form, table UsersSM).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.UserSetup)]
public class UserSetupController : ApiControllerBase
{
    private readonly IUserSetupService _users;

    public UserSetupController(IUserSetupService users)
    {
        _users = users;
    }

    [HttpGet]
    public async Task<ActionResult<UserSetupResponse>> Users() => Ok(await _users.GetAsync(CurrentUserId, CurrentUserIsSuperUser));

    [HttpPost]
    public async Task<IActionResult> Save(SaveSetupUserRequest request) => ToAction(await _users.SaveAsync(request, CurrentUserId));

    /// <summary>Only for users with delete permission; never yourself or the last admin.</summary>
    [HttpPost]
    public async Task<IActionResult> Delete(DeleteSetupUserRequest request) =>
        ToAction(await _users.DeleteAsync(request.UserId, CurrentUserId, CurrentUserIsSuperUser));

    private IActionResult ToAction(Result result) => UserSetupResults.ToAction(this, result);
}

/// <summary>Back Office > Settings > Change Password (legacy ChangeUserPassword).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.ChangePassword)]
public class ChangePasswordController : ApiControllerBase
{
    private readonly IChangePasswordService _passwords;

    public ChangePasswordController(IChangePasswordService passwords)
    {
        _passwords = passwords;
    }

    [HttpGet]
    public async Task<ActionResult<ChangePasswordData>> Data() => Ok(await _passwords.GetAsync(CurrentUserId, CurrentUserIsSuperUser));

    /// <summary>Admins may change anyone's password; others only their own (403 otherwise).</summary>
    [HttpPost]
    public async Task<IActionResult> Change(ChangePasswordRequest request) =>
        UserSetupResults.ToAction(this, await _passwords.ChangeAsync(request, CurrentUserId, CurrentUserIsSuperUser));
}

/// <summary>Back Office > Settings > Conference Log Clear (legacy frmConferenceLogClear).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.ConferenceLogClear)]
public class ConferenceLogClearController : ApiControllerBase
{
    private readonly IConferenceLogService _logs;

    public ConferenceLogClearController(IConferenceLogService logs)
    {
        _logs = logs;
    }

    [HttpGet]
    public async Task<ActionResult<ConferenceLogResponse>> Logs() => Ok(await _logs.GetAsync(CurrentUserId));

    [HttpPost]
    public async Task<IActionResult> Clear(ClearConferenceRequest request) =>
        UserSetupResults.ToAction(this, await _logs.ClearUserAsync(request.UserId, CurrentUserId));

    [HttpPost]
    public async Task<IActionResult> ClearAll() => UserSetupResults.ToAction(this, await _logs.ClearAllAsync());

    [HttpPost]
    public async Task<IActionResult> RebuildIndexes() => UserSetupResults.ToAction(this, await _logs.RebuildIndexesAsync());
}

internal static class UserSetupResults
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
