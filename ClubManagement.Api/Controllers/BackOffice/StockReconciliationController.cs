using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.StockReconciliation)]
public sealed class StockReconciliationController : ApiControllerBase
{
    private readonly IStockReconciliationService _service;
    public StockReconciliationController(IStockReconciliationService service) => _service = service;
    [HttpGet] public async Task<ActionResult<StockReconciliationData>> Data() => Ok(await _service.GetDataAsync());
    [HttpGet] public async Task<ActionResult<List<StockReconciliationLotDto>>> Lots(int shopId, int? groupId, int? rawMaterialId) => Ok(await _service.GetLotsAsync(shopId, groupId, rawMaterialId));
    [HttpGet] public async Task<ActionResult<List<StockReconciliationHistoryDto>>> History(DateTime fromDate, DateTime toDate) => Ok(await _service.GetHistoryAsync(fromDate, toDate));
    [HttpGet] public async Task<ActionResult<List<StockReconciliationLotDto>>> Report(string reconciliationNo) => Ok(await _service.GetReportAsync(reconciliationNo));
    [HttpPost] public async Task<IActionResult> Save(SaveStockReconciliationRequest request)
    {
        var result = await _service.SaveAsync(CurrentUserId, request);
        return result.Succeeded ? Ok(result) : BadRequest(result);
    }
}
