using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Setup > Supplier Setup > Supplier Management (legacy FrmSupplierEntry).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.SupplierManagement)]
public class SupplierManagementController : ApiControllerBase
{
    private readonly ISupplierService _service;

    public SupplierManagementController(ISupplierService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<SuppliersResponse>> Suppliers() => Ok(await _service.GetAsync());

    [HttpPost]
    public async Task<IActionResult> Save(SaveSupplierRequest request) => ToAction(await _service.SaveAsync(request, CurrentUserId));

    /// <summary>Refused while anything refers to the record.</summary>
    [HttpPost]
    public async Task<IActionResult> Delete(DeleteByIdRequest request) => ToAction(await _service.DeleteAsync(request.Id));

    private IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
