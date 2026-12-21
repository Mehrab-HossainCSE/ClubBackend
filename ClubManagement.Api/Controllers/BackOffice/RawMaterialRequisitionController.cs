using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace ClubManagement.Api.Controllers.BackOffice;

[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.RawMaterialRequisition)]
public sealed class RawMaterialRequisitionController : ApiControllerBase
{
    private readonly IRawMaterialRequisitionService _service;
    public RawMaterialRequisitionController(IRawMaterialRequisitionService service) => _service = service;
    [HttpGet] public async Task<ActionResult<RawMaterialRequisitionData>> Data() => Ok(await _service.GetAsync(CurrentUserId));
    [HttpPost] public async Task<IActionResult> AddLine(AddRequisitionLineRequest request) => ToAction(await _service.AddLineAsync(CurrentUserId, request));
    [HttpPost] public async Task<IActionResult> RemoveLine(int rawMaterialId) => ToAction(await _service.RemoveLineAsync(CurrentUserId, rawMaterialId));
    [HttpPost] public async Task<IActionResult> Post(PostRequisitionRequest request) => ToAction(await _service.PostAsync(CurrentUserId, request));
    private IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
    private IActionResult ToAction<T>(Result<T> result) => result.Succeeded ? Ok(result) : BadRequest(result);
}

[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.RequisitionApproval)]
public sealed class RawMaterialRequisitionApprovalController : ApiControllerBase
{
    private readonly IRawMaterialRequisitionService _service;
    public RawMaterialRequisitionApprovalController(IRawMaterialRequisitionService service) => _service = service;
    [HttpGet] public async Task<ActionResult<RequisitionApprovalData>> Data(string? poNo) => Ok(await _service.GetApprovalsAsync(poNo));
    [HttpPost] public async Task<IActionResult> Approve(ApproveRequisitionRequest request)
    {
        var result = await _service.ApproveAsync(CurrentUserId, request);
        return result.Succeeded ? Ok(result) : BadRequest(result);
    }
}
