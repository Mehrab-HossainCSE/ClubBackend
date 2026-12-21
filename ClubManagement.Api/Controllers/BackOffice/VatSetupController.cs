using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Setup > VAT Setup (legacy FrmVATSetup).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.VatSetup)]
public class VatSetupController : ApiControllerBase
{
    private readonly IVatSetupService _service;

    public VatSetupController(IVatSetupService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<VatSetupDto>> Vat() => Ok(await _service.GetAsync());

    [HttpPost]
    public async Task<IActionResult> Save(VatSetupDto request) => ToAction(await _service.SaveAsync(request));

    private IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
