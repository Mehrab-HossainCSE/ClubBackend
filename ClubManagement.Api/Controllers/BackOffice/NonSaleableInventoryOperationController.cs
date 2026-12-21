using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

[Authorize(Policy = AppModules.BackOffice)]
public abstract class NonSaleableInventoryControllerBase : ApiControllerBase
{
    private readonly INonSaleableInventoryOperationService _service;
    protected NonSaleableInventoryControllerBase(INonSaleableInventoryOperationService service) => _service = service;
    protected Task<NonSaleableInventoryOperationData> DataAsync() => _service.GetDataAsync();
    protected Task<List<NonSaleableInventoryHistoryDto>> HistoryAsync(DateTime fromDate, DateTime toDate, bool damage) => _service.GetHistoryAsync(fromDate, toDate, damage);
    protected async Task<IActionResult> PostAsync(NonSaleableInventoryOperationRequest request, bool damage)
    {
        var result = await _service.PostAsync(CurrentUserId, request, damage);
        return result.Succeeded ? Ok(result) : BadRequest(result);
    }
}

[MenuPermission(BackOfficeMenus.NonSaleableInventoryPurchase)]
public sealed class NonSaleableInventoryPurchaseController : NonSaleableInventoryControllerBase
{
    public NonSaleableInventoryPurchaseController(INonSaleableInventoryOperationService service) : base(service) { }
    [HttpGet] public Task<NonSaleableInventoryOperationData> Data() => DataAsync();
    [HttpGet] public Task<List<NonSaleableInventoryHistoryDto>> History(DateTime fromDate, DateTime toDate) => HistoryAsync(fromDate, toDate, false);
    [HttpPost] public Task<IActionResult> Post(NonSaleableInventoryOperationRequest request) => PostAsync(request, false);
}

[MenuPermission(BackOfficeMenus.NonSaleableInventoryDamage)]
public sealed class NonSaleableInventoryDamageController : NonSaleableInventoryControllerBase
{
    public NonSaleableInventoryDamageController(INonSaleableInventoryOperationService service) : base(service) { }
    [HttpGet] public Task<NonSaleableInventoryOperationData> Data() => DataAsync();
    [HttpGet] public Task<List<NonSaleableInventoryHistoryDto>> History(DateTime fromDate, DateTime toDate) => HistoryAsync(fromDate, toDate, true);
    [HttpPost] public Task<IActionResult> Post(NonSaleableInventoryOperationRequest request) => PostAsync(request, true);
}
