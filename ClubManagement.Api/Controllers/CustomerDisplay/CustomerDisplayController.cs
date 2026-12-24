using ClubManagement.Business.Interfaces;
using ClubManagement.Models.Common;
using ClubManagement.Models.CustomerDisplay;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.CustomerDisplay;

/// <summary>Only tokens issued for the CustomerDisplay module can call these endpoints.</summary>
[Authorize(Policy = AppModules.CustomerDisplay)]
public class CustomerDisplayController : ApiControllerBase
{
    private readonly ICustomerDisplayService _display;

    public CustomerDisplayController(ICustomerDisplayService display)
    {
        _display = display;
    }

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

    /// <summary>Today's open orders (legacy frmCustomerDisplayNew grid).</summary>
    [HttpGet]
    public async Task<ActionResult<CustomerDisplayResponse>> Orders() => Ok(await _display.GetAsync());
}
