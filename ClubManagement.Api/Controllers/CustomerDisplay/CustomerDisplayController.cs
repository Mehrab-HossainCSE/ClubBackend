using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.CustomerDisplay;

/// <summary>Only tokens issued for the CustomerDisplay module can call these endpoints.</summary>
[Authorize(Policy = AppModules.CustomerDisplay)]
public class CustomerDisplayController : ApiControllerBase
{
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
