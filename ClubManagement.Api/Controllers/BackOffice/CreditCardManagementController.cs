using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Setup > Credit Card Management (legacy CreditCardManagement).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.CreditCardManagement)]
public class CreditCardManagementController : ApiControllerBase
{
    private readonly ICreditCardService _cards;

    public CreditCardManagementController(ICreditCardService cards)
    {
        _cards = cards;
    }

    [HttpGet]
    public async Task<ActionResult<List<CreditCardDto>>> Cards() => Ok(await _cards.GetAsync());

    [HttpPost]
    public async Task<IActionResult> Save(SaveCreditCardRequest request)
    {
        Result result = await _cards.SaveAsync(request);
        return result.Succeeded ? Ok(result) : BadRequest(result);
    }
}
