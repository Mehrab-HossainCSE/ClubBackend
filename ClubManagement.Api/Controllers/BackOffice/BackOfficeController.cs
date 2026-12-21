using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Only tokens issued for the BackOffice module can call these endpoints.</summary>
[Authorize(Policy = AppModules.BackOffice)]
public class BackOfficeController : ApiControllerBase
{
    private readonly IUserMenuService _userMenus;

    public BackOfficeController(IUserMenuService userMenus)
    {
        _userMenus = userMenus;
    }

    /// <summary>The Back Office menus the signed-in user may open (the sidebar). The Dashboard is not listed: it is open to all.</summary>
    [HttpGet]
    public async Task<ActionResult<List<MyMenuDto>>> MyMenus() =>
        Ok(await _userMenus.GetMyMenusAsync(CurrentUserId, CurrentUserIsSuperUser));

    [HttpGet]
    public ActionResult<DashboardResponse> Dashboard()
    {
        return Ok(new DashboardResponse
        {
            UserId = CurrentUserId,
            UserName = CurrentUserName,
            Module = CurrentModule,
            ServerDate = DateTime.Now
        });
    }
}
