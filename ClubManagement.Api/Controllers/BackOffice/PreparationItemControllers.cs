using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace ClubManagement.Api.Controllers.BackOffice;

[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.PreparationItem)]
public sealed class PreparationItemController : ApiControllerBase
{
    private readonly IPreparationItemService _service;
    public PreparationItemController(IPreparationItemService service) => _service = service;
    [HttpGet] public async Task<ActionResult<PreparationItemOperationData>> Data() => Ok(await _service.GetProductionDataAsync());
    [HttpGet] public async Task<IActionResult> Preview(int itemId, decimal batchQty)
    {
        var result = await _service.GetProductionPreviewAsync(itemId, batchQty);
        return result.Succeeded ? Ok(result) : BadRequest(result);
    }
    [HttpPost] public async Task<IActionResult> Save(SavePreparationItemProductionRequest request)
    {
        var result = await _service.SaveProductionAsync(CurrentUserId, request);
        return result.Succeeded ? Ok(result) : BadRequest(result);
    }
}

[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.PreparationItemDonation)]
public sealed class PreparationItemDonationController : ApiControllerBase
{
    private readonly IPreparationItemService _service;
    public PreparationItemDonationController(IPreparationItemService service) => _service = service;
    [HttpGet] public async Task<ActionResult<PreparationItemDonationData>> Data() => Ok(await _service.GetDonationDataAsync());
    [HttpPost] public async Task<IActionResult> Save(PreparationItemDonationBatchRequest request)
    {
        var result = await _service.DonateAsync(CurrentUserId, request);
        return result.Succeeded ? Ok(result) : BadRequest(result);
    }
}
