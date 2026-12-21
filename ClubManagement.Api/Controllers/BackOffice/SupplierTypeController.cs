using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Setup > Supplier Setup > Supplier Type (legacy SupplierTypeManagement).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.SupplierType)]
public class SupplierTypeController : ApiControllerBase
{
    private readonly ISupplierTypeService _service;

    public SupplierTypeController(ISupplierTypeService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<List<SupplierTypeDto>>> Types() => Ok(await _service.GetAsync());

    [HttpPost]
    public async Task<IActionResult> Save(SaveSupplierTypeRequest request) => ToAction(await _service.SaveAsync(request, CurrentUserId));

    /// <summary>Refused while anything refers to the record.</summary>
    [HttpPost]
    public async Task<IActionResult> Delete(DeleteByIdRequest request) => ToAction(await _service.DeleteAsync(request.Id));

    private IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
