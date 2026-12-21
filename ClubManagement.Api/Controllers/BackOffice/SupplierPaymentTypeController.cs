using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Setup > Supplier Setup > Supplier Payment Type (legacy SupplierPaymentTypeManagement).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.SupplierPaymentType)]
public class SupplierPaymentTypeController : ApiControllerBase
{
    private readonly ISupplierPaymentTypeService _service;

    public SupplierPaymentTypeController(ISupplierPaymentTypeService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<List<SupplierPaymentTypeDto>>> Types() => Ok(await _service.GetAsync());

    [HttpPost]
    public async Task<IActionResult> Save(SaveSupplierPaymentTypeRequest request) => ToAction(await _service.SaveAsync(request, CurrentUserId));

    /// <summary>Refused while anything refers to the record.</summary>
    [HttpPost]
    public async Task<IActionResult> Delete(DeleteByIdRequest request) => ToAction(await _service.DeleteAsync(request.Id));

    private IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
