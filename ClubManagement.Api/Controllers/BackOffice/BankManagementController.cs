using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Setup > Bank Management (legacy BankManagement).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.BankManagement)]
public class BankManagementController : ApiControllerBase
{
    private readonly IBankService _banks;

    public BankManagementController(IBankService banks)
    {
        _banks = banks;
    }

    [HttpGet]
    public async Task<ActionResult<List<BankDto>>> Banks() => Ok(await _banks.GetAsync());

    [HttpPost]
    public async Task<IActionResult> Save(SaveBankRequest request)
    {
        Result result = await _banks.SaveAsync(request);
        return result.Succeeded ? Ok(result) : BadRequest(result);
    }
}
