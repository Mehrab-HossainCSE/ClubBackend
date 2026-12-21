using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>
/// Back Office > User Management: user-wise menu assignment (legacy UserWiseMenuDistribution).
/// Menus come from FB_UserMenu; the assigned MenuIds are saved in UsersSM.WebMenuIds.
/// </summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.UserManagement)]
public class UserManagementController : ApiControllerBase
{
    private readonly IUserMenuService _userMenus;

    public UserManagementController(IUserMenuService userMenus)
    {
        _userMenus = userMenus;
    }

    [HttpGet]
    public async Task<ActionResult<List<BackOfficeUserDto>>> Users() => Ok(await _userMenus.GetUsersAsync());

    [HttpGet]
    public async Task<IActionResult> UserMenus([FromQuery] string userId) =>
        ToAction(await _userMenus.GetUserMenusAsync(userId ?? string.Empty));

    [HttpPost]
    public async Task<IActionResult> SaveUserMenus(SaveUserMenusRequest request) =>
        ToAction(await _userMenus.SaveUserMenusAsync(request));

    private IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
