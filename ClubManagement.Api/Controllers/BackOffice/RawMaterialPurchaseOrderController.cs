using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.RawMaterialPurchaseOrder)]
public sealed class RawMaterialPurchaseOrderController : ApiControllerBase
{
    private readonly IRawMaterialPurchaseOrderService _service;
    public RawMaterialPurchaseOrderController(IRawMaterialPurchaseOrderService service) => _service = service;
    [HttpGet] public async Task<ActionResult<RawMaterialPurchaseOrderData>> Data() => Ok(await _service.GetAsync(CurrentUserId));
    [HttpPost] public async Task<IActionResult> AddLine(PurchaseOrderAddLineRequest request) => ToAction(await _service.AddLineAsync(CurrentUserId, request));
    [HttpPost] public async Task<IActionResult> RemoveLine(int rawMaterialId) => ToAction(await _service.RemoveLineAsync(CurrentUserId, rawMaterialId));
    [HttpPost] public async Task<IActionResult> LoadRequisition(LoadApprovedRequisitionRequest request) => ToAction(await _service.LoadApprovedRequisitionAsync(CurrentUserId, request));
    [HttpPost] public async Task<IActionResult> Post(PostPurchaseOrderRequest request) => ToAction(await _service.PostAsync(CurrentUserId, request));
    private IActionResult ToAction(ClubManagement.Models.Responses.Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
    private IActionResult ToAction<T>(ClubManagement.Models.Responses.Result<T> result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
