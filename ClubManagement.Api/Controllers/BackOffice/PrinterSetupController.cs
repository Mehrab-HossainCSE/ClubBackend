using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Setup > Printer Setup (legacy PrinterManagement).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.PrinterSetup)]
public class PrinterSetupController : ApiControllerBase
{
    private readonly IPrinterSetupService _service;

    public PrinterSetupController(IPrinterSetupService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<PrinterSetupResponse>> Areas() => Ok(await _service.GetAsync());

    [HttpPost]
    public async Task<IActionResult> Save(SavePrinterSetupRequest request) => ToAction(await _service.SaveAsync(request));

    private IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
