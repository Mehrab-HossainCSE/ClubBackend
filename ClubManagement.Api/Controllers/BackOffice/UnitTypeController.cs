using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>
/// Back Office > Setup > Unit Type, and Setup > Raw Material Setup > Unit Type Management: legacy opens
/// UnitTypeManagement from both menus, so either one allows these endpoints.
/// </summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.UnitType, BackOfficeMenus.UnitTypeManagement)]
public class UnitTypeController : ApiControllerBase
{
    private readonly IUnitTypeService _units;

    public UnitTypeController(IUnitTypeService units)
    {
        _units = units;
    }

    [HttpGet]
    public async Task<ActionResult<List<UnitTypeDto>>> Units() => Ok(await _units.GetAsync());

    [HttpPost]
    public async Task<IActionResult> Save(SaveUnitTypeRequest request) => ToAction(await _units.SaveAsync(request));

    /// <summary>Refused while anything refers to the unit.</summary>
    [HttpPost]
    public async Task<IActionResult> Delete(DeleteByIdRequest request) => ToAction(await _units.DeleteAsync(request.Id));

    private IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
