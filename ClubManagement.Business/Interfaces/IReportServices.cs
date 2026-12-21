using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

/// <summary>Wraps report rows with the company heading (Company Setup) and the time and user that made them.</summary>
public interface IReportHeaderService
{
    Task<ReportResponse<T>> BuildAsync<T>(List<T> rows, string generatedBy);

    /// <summary>Sets the heading of a report that carries more than one list.</summary>
    Task<TReport> FillAsync<TReport>(TReport report, string generatedBy) where TReport : ReportHeader;
}

/// <summary>Reports > Stock Report.</summary>
public interface IStockReportService
{
    Task<StockReportLookups> GetLookupsAsync();

    Task<Result<ReportResponse<RawMaterialStockRow>>> GetRawMaterialStockAsync(RawMaterialStockReportRequest request, string generatedBy);

    Task<Result<RawMaterialConsumptionReport>> GetRawMaterialConsumptionAsync(RawMaterialConsumptionReportRequest request, string generatedBy);

    Task<Result<RawMaterialReceiveReport>> GetRawMaterialReceiveAsync(RawMaterialReceiveReportRequest request, string generatedBy);

    Task<Result<ReportResponse<DamageLostRow>>> GetDamageLostAsync(DamageLostReportRequest request, string generatedBy);

    Task<Result<ReportResponse<SupplierReturnRow>>> GetSupplierReturnsAsync(SupplierReturnReportRequest request, string generatedBy);

    Task<Result<ReportResponse<PeriodicalStockRow>>> GetPeriodicalStockAsync(PeriodicalStockReportRequest request, string generatedBy);
}
