using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Setup > Software Configuration (legacy FrmGlobalSetup).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.SoftwareConfiguration)]
public class SoftwareConfigurationController : ApiControllerBase
{
    private readonly ISoftwareConfigurationService _service;

    public SoftwareConfigurationController(ISoftwareConfigurationService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<SoftwareConfigurationDto>> Configuration() => Ok(await _service.GetAsync());

    [HttpPost]
    public async Task<IActionResult> Save(SoftwareConfigurationDto request) => ToAction(await _service.SaveAsync(request));

    private IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
