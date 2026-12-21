using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>The heading every HTML report prints: CompanyInfo name, address, VAT no and logo (Company Setup).</summary>
public class ReportHeaderService : IReportHeaderService
{
    private readonly ICompanyRepository _companies;
    private readonly TimeProvider _clock;

    public ReportHeaderService(ICompanyRepository companies, TimeProvider clock)
    {
        _companies = companies;
        _clock = clock;
    }

    public Task<ReportResponse<T>> BuildAsync<T>(List<T> rows, string generatedBy) =>
        FillAsync(new ReportResponse<T> { Rows = rows }, generatedBy);

    public async Task<TReport> FillAsync<TReport>(TReport report, string generatedBy) where TReport : ReportHeader
    {
        var company = await _companies.GetAsync() ?? new CompanyInfoDto();
        report.Company = new ReportCompanyDto
        {
            CompanyName = company.CompanyName,
            CompanyAddress = company.CompanyAddress,
            VATRegNo = company.VATRegNo,
            LogoUrl = company.ImageUrl
        };
        report.GeneratedAt = _clock.GetLocalNow().DateTime;
        report.GeneratedBy = generatedBy;
        return report;
    }
}

/// <summary>
/// Reports > Stock Report. Each report runs the legacy report's stored procedure unchanged;
/// the web adds the company heading and prints the rows as an HTML page.
/// </summary>
public class StockReportService : IStockReportService
{
    /// <summary>The warehouse's ShopId in the stock tables (legacy LoadKitchen adds it as "Warehouse").</summary>
    public const int WarehouseId = 9999;

    private readonly IStockReportRepository _reports;
    private readonly IReportHeaderService _header;

    public StockReportService(IStockReportRepository reports, IReportHeaderService header)
    {
        _reports = reports;
        _header = header;
    }

    public Task<StockReportLookups> GetLookupsAsync() => _reports.GetLookupsAsync();

    // Legacy FrmRawMaterialStockReport (R001).
    public async Task<Result<ReportResponse<RawMaterialStockRow>>> GetRawMaterialStockAsync(RawMaterialStockReportRequest request, string generatedBy)
    {
        var error = CheckFilters(request.GroupId, request.RawMaterialId, request.LocationId);
        if (error is null && !Enum.IsDefined(request.Balance))
        {
            error = "Choose which stock to show.";
        }
        if (error is not null)
        {
            return Result<ReportResponse<RawMaterialStockRow>>.Fail(error);
        }

        // The procedures sort by kitchen, by group or by expiry depending on the option; the page groups by
        // warehouse / kitchen, so one order is used for every option.
        var rows = (await _reports.GetRawMaterialStockAsync(request))
            .OrderBy(r => r.DepartmentName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.ExpireDate)
            .ToList();

        return Result<ReportResponse<RawMaterialStockRow>>.Success(await _header.BuildAsync(rows, generatedBy));
    }

    // Legacy FrmRawMaterialConsumtionController (R002). Summary also lists the non-inventory items sold, as legacy's
    // sub-report; the web limits that list to the chosen kitchen too (legacy always passed "-1", every kitchen).
    public async Task<Result<RawMaterialConsumptionReport>> GetRawMaterialConsumptionAsync(RawMaterialConsumptionReportRequest request, string generatedBy)
    {
        var error = CheckPeriod(request.FromDate, request.ToDate) ?? CheckFilters(request.GroupId, request.RawMaterialId, request.KitchenId);
        if (error is not null)
        {
            return Result<RawMaterialConsumptionReport>.Fail(error);
        }

        var from = request.FromDate!.Value.Date;
        var to = request.ToDate!.Value.Date;
        var report = new RawMaterialConsumptionReport
        {
            Rows = await _reports.GetRawMaterialConsumptionAsync(from, to, request.GroupId, request.RawMaterialId, request.KitchenId)
        };
        if (request.Summary)
        {
            report.NonInventory = (await _reports.GetNonInventorySalesAsync(from, to, request.KitchenId))
                .OrderBy(r => r.CategoryName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.ItemName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        return Result<RawMaterialConsumptionReport>.Success(await _header.FillAsync(report, generatedBy));
    }

    // Legacy ReceiveReportRestuarantController (R003): Details, Summary or Supplier Summary of the raw materials received.
    public async Task<Result<RawMaterialReceiveReport>> GetRawMaterialReceiveAsync(RawMaterialReceiveReportRequest request, string generatedBy)
    {
        var error = CheckPeriod(request.FromDate, request.ToDate) ?? CheckFilters(request.GroupId, request.RawMaterialId, -1);
        if (error is null && request.SupplierId != -1 && request.SupplierId <= 0)
        {
            error = "Choose a supplier.";
        }
        if (error is null && !Enum.IsDefined(request.Type))
        {
            error = "Choose the report type.";
        }
        if (error is not null)
        {
            return Result<RawMaterialReceiveReport>.Fail(error);
        }
        var report = await _reports.GetRawMaterialReceiveAsync(request);
        return Result<RawMaterialReceiveReport>.Success(await _header.FillAsync(report, generatedBy));
    }

    // Legacy DamageLostReportRestuarantController (R004): Details and Summary read the same lines; the page adds them up.
    public async Task<Result<ReportResponse<DamageLostRow>>> GetDamageLostAsync(DamageLostReportRequest request, string generatedBy)
    {
        var error = CheckPeriod(request.FromDate, request.ToDate) ?? CheckFilters(request.GroupId, request.RawMaterialId, -1);
        if (error is null && request.SupplierId != -1 && request.SupplierId <= 0)
        {
            error = "Choose a supplier.";
        }
        if (error is not null)
        {
            return Result<ReportResponse<DamageLostRow>>.Fail(error);
        }
        var rows = (await _reports.GetDamageLostAsync(request))
            .OrderBy(r => r.ReturnDate)
            .ThenBy(r => r.ChallanNo, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return Result<ReportResponse<DamageLostRow>>.Success(await _header.BuildAsync(rows, generatedBy));
    }

    // Legacy SupplierReturnReportController (R005): Details and Summary read the same lines; the page adds them up.
    public async Task<Result<ReportResponse<SupplierReturnRow>>> GetSupplierReturnsAsync(SupplierReturnReportRequest request, string generatedBy)
    {
        var error = CheckPeriod(request.FromDate, request.ToDate) ?? CheckFilters(request.GroupId, request.RawMaterialId, -1);
        if (error is null && request.SupplierId != -1 && request.SupplierId <= 0)
        {
            error = "Choose a supplier.";
        }
        if (error is not null)
        {
            return Result<ReportResponse<SupplierReturnRow>>.Fail(error);
        }
        var rows = (await _reports.GetSupplierReturnsAsync(request))
            .OrderBy(r => r.ReturnDate)
            .ThenBy(r => r.ReturnChallanNo, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return Result<ReportResponse<SupplierReturnRow>>.Success(await _header.BuildAsync(rows, generatedBy));
    }

    // Legacy PeriodicalStockReportController (R026): warehouse or one kitchen, by group then name.
    public async Task<Result<ReportResponse<PeriodicalStockRow>>> GetPeriodicalStockAsync(PeriodicalStockReportRequest request, string generatedBy)
    {
        var error = CheckPeriod(request.FromDate, request.ToDate)
            ?? (request.LocationId <= 0 ? "Choose the warehouse or a kitchen." : CheckFilters(request.GroupId, request.RawMaterialId, request.LocationId));
        if (error is not null)
        {
            return Result<ReportResponse<PeriodicalStockRow>>.Fail(error);
        }
        var rows = (await _reports.GetPeriodicalStockAsync(request))
            .OrderBy(r => r.GroupName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return Result<ReportResponse<PeriodicalStockRow>>.Success(await _header.BuildAsync(rows, generatedBy));
    }

    /// <summary>Legacy: "Start Date Can not be greater than End Date...".</summary>
    private static string? CheckPeriod(DateTime? from, DateTime? to)
    {
        if (from is null)
        {
            return "Choose the start date.";
        }
        if (to is null)
        {
            return "Choose the end date.";
        }
        if (from.Value.Date > to.Value.Date)
        {
            return "Start date can't be later than end date.";
        }
        return null;
    }

    /// <summary>-1 means "all"; anything else must be a real id (warehouse = 9999).</summary>
    private static string? CheckFilters(int groupId, int rawMaterialId, int locationId)
    {
        if (groupId != -1 && groupId <= 0)
        {
            return "Choose a raw material group.";
        }
        if (rawMaterialId != -1 && rawMaterialId <= 0)
        {
            return "Choose a raw material.";
        }
        if (locationId != -1 && locationId <= 0)
        {
            return "Choose a kitchen.";
        }
        return null;
    }
}
