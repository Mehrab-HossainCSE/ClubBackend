using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.Extensions.Options;

namespace ClubManagement.Business.Services;

public sealed class StockReconciliationService : IStockReconciliationService
{
    private readonly IStockReconciliationRepository _repository;
    private readonly StockReconciliationSettings _settings;
    public StockReconciliationService(IStockReconciliationRepository repository, IOptions<StockReconciliationSettings> settings)
    {
        _repository = repository;
        _settings = settings.Value;
    }

    public Task<StockReconciliationData> GetDataAsync() => _repository.GetDataAsync();
    public Task<List<StockReconciliationLotDto>> GetLotsAsync(int shopId, int? groupId, int? rawMaterialId) => _repository.GetLotsAsync(shopId, groupId, rawMaterialId);
    public Task<List<StockReconciliationHistoryDto>> GetHistoryAsync(DateTime fromDate, DateTime toDate) => _repository.GetHistoryAsync(fromDate.Date, toDate.Date);
    public Task<List<StockReconciliationLotDto>> GetReportAsync(string reconciliationNo) => _repository.GetReportAsync(reconciliationNo);

    public async Task<Result<StockReconciliationResultDto>> SaveAsync(string userId, SaveStockReconciliationRequest request)
    {
        if (string.IsNullOrEmpty(_settings.AuthorizationPassword))
            return Result<StockReconciliationResultDto>.Fail("The stock reconciliation password is not set on the server.");
        if (!string.Equals(request.AuthorizationPassword, _settings.AuthorizationPassword, StringComparison.Ordinal))
            return Result<StockReconciliationResultDto>.Fail("Incorrect password. Please try again.");
        if (request.ShopId != 9999 && request.ShopId < 1000)
            return Result<StockReconciliationResultDto>.Fail("Select a valid warehouse or kitchen.");
        if (request.Lines.Count == 0 || request.Lines.Any(x => x.RawMaterialId <= 0 || x.ExpireDate == default || x.StockQty < 0 || x.PhysicalQty < 0 || x.StockQty > 10_000_000 || x.PhysicalQty > 10_000_000 || decimal.Round(x.StockQty, 4) != x.StockQty || decimal.Round(x.PhysicalQty, 4) != x.PhysicalQty))
            return Result<StockReconciliationResultDto>.Fail("Enter a valid physical quantity for each stock lot.");
        if (request.Lines.GroupBy(x => new { x.RawMaterialId, Date = x.ExpireDate.Date }).Any(g => g.Count() > 1))
            return Result<StockReconciliationResultDto>.Fail("A stock lot can only be reconciled once in a submission.");

        var number = await _repository.SaveAsync(userId, request);
        return number is null
            ? Result<StockReconciliationResultDto>.Fail("Stock changed or a selected lot is unavailable. Reload the stock list and try again.")
            : SetupRules.Saved(new StockReconciliationResultDto { StockReconciliationNo = number }, "Stock reconciliation done successfully");
    }
}
