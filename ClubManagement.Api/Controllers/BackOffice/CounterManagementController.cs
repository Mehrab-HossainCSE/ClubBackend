using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Setup > Counter Management (legacy FrmCounterManagement).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.CounterManagement)]
public class CounterManagementController : ApiControllerBase
{
    private readonly ICounterService _counters;

    public CounterManagementController(ICounterService counters)
    {
        _counters = counters;
    }

    [HttpGet]
    public async Task<ActionResult<CountersResponse>> Counters() => Ok(await _counters.GetAsync());

    [HttpPost]
    public async Task<IActionResult> Save(SaveCounterRequest request) => ToAction(await _counters.SaveAsync(request, CurrentUserId));

    private IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
