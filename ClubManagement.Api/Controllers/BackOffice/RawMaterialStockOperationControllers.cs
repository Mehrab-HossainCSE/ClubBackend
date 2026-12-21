using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace ClubManagement.Api.Controllers.BackOffice;

[Authorize(Policy = AppModules.BackOffice)]
public sealed class RawMaterialReceivingController : ApiControllerBase
{
    private readonly IRawMaterialStockOperationService _service;
    public RawMaterialReceivingController(IRawMaterialStockOperationService service) => _service = service;
    [HttpGet, MenuPermission(BackOfficeMenus.RawMaterialReceiving)] public async Task<ActionResult<ReceivingData>> Data() => Ok(await _service.GetReceivingAsync());
    [HttpGet, MenuPermission(BackOfficeMenus.RawMaterialReceiving)] public async Task<ActionResult<List<UnreceivedPurchaseOrderLineDto>>> Lines(string poNo) => Ok(await _service.GetPurchaseOrderLinesAsync(poNo));
    [HttpPost, MenuPermission(BackOfficeMenus.RawMaterialReceiving)] public async Task<IActionResult> Post(ReceivePurchaseOrderRequest request) => ToAction(await _service.ReceiveAsync(CurrentUserId, request));
    private IActionResult ToAction<T>(Result<T> result) => result.Succeeded ? Ok(result) : BadRequest(result);
}

[Authorize(Policy = AppModules.BackOffice)]
public sealed class RawMaterialReturnController : ApiControllerBase
{
    private readonly IRawMaterialStockOperationService _service;
    public RawMaterialReturnController(IRawMaterialStockOperationService service) => _service = service;
    [HttpGet, MenuPermission(BackOfficeMenus.RawMaterialReturn)] public async Task<ActionResult<StockOperationData>> Data() => Ok(await _service.GetStockOperationDataAsync());
    [HttpPost, MenuPermission(BackOfficeMenus.RawMaterialReturn)] public async Task<IActionResult> Post(StockOperationRequest request) => ToAction(await _service.PostStockOperationAsync(CurrentUserId, request, false));
    private IActionResult ToAction<T>(Result<T> result) => result.Succeeded ? Ok(result) : BadRequest(result);
}

[Authorize(Policy = AppModules.BackOffice)]
public sealed class RawMaterialDamageLostController : ApiControllerBase
{
    private readonly IRawMaterialStockOperationService _service;
    public RawMaterialDamageLostController(IRawMaterialStockOperationService service) => _service = service;
    [HttpGet, MenuPermission(BackOfficeMenus.RawMaterialDamageLost)] public async Task<ActionResult<StockOperationData>> Data() => Ok(await _service.GetStockOperationDataAsync());
    [HttpPost, MenuPermission(BackOfficeMenus.RawMaterialDamageLost)] public async Task<IActionResult> Post(StockOperationRequest request) => ToAction(await _service.PostStockOperationAsync(CurrentUserId, request, true));
    private IActionResult ToAction<T>(Result<T> result) => result.Succeeded ? Ok(result) : BadRequest(result);
}

[Authorize(Policy = AppModules.BackOffice)]
public sealed class RawMaterialReturnChallanWiseController : ApiControllerBase
{
    private readonly IRawMaterialStockOperationService _service;
    public RawMaterialReturnChallanWiseController(IRawMaterialStockOperationService service) => _service = service;
    [HttpGet, MenuPermission(BackOfficeMenus.RawMaterialReturnChallanWise)] public async Task<ActionResult<ChallanReturnData>> Data(int? supplierId) => Ok(await _service.GetChallanReturnsAsync(supplierId));
    [HttpPost, MenuPermission(BackOfficeMenus.RawMaterialReturnChallanWise)] public async Task<IActionResult> Post(PostChallanReturnRequest request)
    {
        var result = await _service.PostChallanReturnAsync(CurrentUserId, request);
        return result.Succeeded ? Ok(result) : BadRequest(result);
    }
}

[Authorize(Policy = AppModules.BackOffice)]
public sealed class IssueToKitchenController : ApiControllerBase
{
    private readonly IRawMaterialStockOperationService _service;
    public IssueToKitchenController(IRawMaterialStockOperationService service) => _service = service;
    [HttpGet, MenuPermission(BackOfficeMenus.IssueToKitchen)]
    public async Task<ActionResult<KitchenOperationData>> Data() => Ok(await _service.GetKitchenIssueDataAsync());
    [HttpPost, MenuPermission(BackOfficeMenus.IssueToKitchen)]
    public async Task<IActionResult> Post(PostKitchenIssueRequest request)
    {
        var result = await _service.PostKitchenIssueAsync(CurrentUserId, request);
        return result.Succeeded ? Ok(result) : BadRequest(result);
    }
}

[Authorize(Policy = AppModules.BackOffice)]
public sealed class ReceiveInKitchenController : ApiControllerBase
{
    private readonly IRawMaterialStockOperationService _service;
    public ReceiveInKitchenController(IRawMaterialStockOperationService service) => _service = service;
    [HttpGet, MenuPermission(BackOfficeMenus.ReceiveInKitchen)]
    public async Task<ActionResult<List<PendingKitchenIssueDto>>> Pending() => Ok(await _service.GetPendingKitchenIssuesAsync());
    [HttpGet, MenuPermission(BackOfficeMenus.ReceiveInKitchen)]
    public async Task<ActionResult<List<PendingKitchenIssueLineDto>>> Lines([FromQuery] string challanNo) =>
        Ok(await _service.GetPendingKitchenIssueLinesAsync(challanNo));
    [HttpPost, MenuPermission(BackOfficeMenus.ReceiveInKitchen)]
    public async Task<IActionResult> Post(ReceiveKitchenChallanRequest request)
    {
        var result = await _service.ReceiveKitchenChallanAsync(CurrentUserId, request);
        return result.Succeeded ? Ok(result) : BadRequest(result);
    }
}

[Authorize(Policy = AppModules.BackOffice)]
public sealed class KitchenReturnController : ApiControllerBase
{
    private readonly IRawMaterialStockOperationService _service;
    public KitchenReturnController(IRawMaterialStockOperationService service) => _service = service;
    [HttpGet, MenuPermission(BackOfficeMenus.KitchenReturn)]
    public async Task<ActionResult<KitchenOperationData>> Data() => Ok(await _service.GetKitchenReturnDataAsync());
    [HttpPost, MenuPermission(BackOfficeMenus.KitchenReturn)]
    public async Task<IActionResult> Post(PostKitchenReturnRequest request)
    {
        var result = await _service.PostKitchenReturnAsync(CurrentUserId, request);
        return result.Succeeded ? Ok(result) : BadResult(result);
    }
    private IActionResult BadResult(Result<string> result) => BadRequest(result);
}
