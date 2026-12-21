using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Reports > Recipe Report (legacy R029).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.RecipeReport)]
public class RecipeReportsController : ApiControllerBase
{
    private readonly IRecipeReportService _reports;
    private readonly IRecipeService _recipes;

    public RecipeReportsController(IRecipeReportService reports, IRecipeService recipes)
    {
        _reports = reports;
        _recipes = recipes;
    }

    [HttpGet]
    public async Task<ActionResult<RecipeSetupResponse>> Lookups() => Ok(await _recipes.GetSetupAsync(RecipeKind.Item));

    [HttpGet]
    public async Task<IActionResult> Recipe([FromQuery] RecipeReportRequest request)
    {
        var result = await _reports.GetAsync(request, CurrentUserName);
        return result.Succeeded ? Ok(result) : BadRequest(result);
    }
}
