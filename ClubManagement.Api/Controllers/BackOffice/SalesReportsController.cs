using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>
/// Back Office > Reports > Sales Report. Every report returns one page of its rows (Page, PageSize) with the totals of
/// the whole report and the company heading; AllPages returns everything, for printing.
/// </summary>
[Authorize(Policy = AppModules.BackOffice)]
public class SalesReportsController : ApiControllerBase
{
    private readonly ISalesReportService _reports;

    public SalesReportsController(ISalesReportService reports)
    {
        _reports = reports;
    }

    /// <summary>Categories, items, kitchens, service types, waiters and areas for the filters: open to any sales report.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.SalesSummaryReport, BackOfficeMenus.SalesDetailsReport, BackOfficeMenus.WaiterWiseSalesReport,
        BackOfficeMenus.ItemWiseSaleReport, BackOfficeMenus.CategoryWiseSaleReport, BackOfficeMenus.MonthWiseSaleReport,
        BackOfficeMenus.TopSellerReport, BackOfficeMenus.WorstSellerReport, BackOfficeMenus.TimeWiseSaleReport,
        BackOfficeMenus.MemberSalesReport, BackOfficeMenus.AreaWiseSalesReport, BackOfficeMenus.SalesVoidReport,
        BackOfficeMenus.ProductionVsSaleReport, BackOfficeMenus.PaidUnpaidInvoiceReport)]
    public async Task<ActionResult<SalesReportLookups>> Lookups() => Ok(await _reports.GetLookupsAsync());

    /// <summary>Members, member categories and active statuses: only for the Member Sales Report.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.MemberSalesReport)]
    public async Task<ActionResult<SalesReportMemberLookups>> MemberLookups() => Ok(await _reports.GetMemberLookupsAsync());

    /// <summary>Legacy FrmSaleSummaryReportController (R008).</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.SalesSummaryReport)]
    public Task<IActionResult> SalesSummary([FromQuery] SalesReportRequest request) => ReportAsync(SalesReportKind.SalesSummary, request);

    /// <summary>Legacy FrmSaleDetailsReportController (R009).</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.SalesDetailsReport)]
    public Task<IActionResult> SalesDetails([FromQuery] SalesReportRequest request) => ReportAsync(SalesReportKind.SalesDetails, request);

    /// <summary>Legacy FrmWaiterWiseSalesSummaryReport (R010).</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.WaiterWiseSalesReport)]
    public Task<IActionResult> WaiterWise([FromQuery] SalesReportRequest request) => ReportAsync(SalesReportKind.WaiterWise, request);

    /// <summary>Legacy FrmItemWiseSaleSummaryReport (R011): Type Summary, Category, Complementary or NonInventory.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.ItemWiseSaleReport)]
    public Task<IActionResult> ItemWise([FromQuery] SalesReportRequest request) => ReportAsync(SalesReportKind.ItemWise, request);

    /// <summary>Legacy CategorySalesSummaryReportController (R012).</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.CategoryWiseSaleReport)]
    public Task<IActionResult> CategoryWise([FromQuery] SalesReportRequest request) => ReportAsync(SalesReportKind.CategoryWise, request);

    /// <summary>Legacy FrmMonthWiseSaleReport (R013).</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.MonthWiseSaleReport)]
    public Task<IActionResult> MonthWise([FromQuery] SalesReportRequest request) => ReportAsync(SalesReportKind.MonthWise, request);

    /// <summary>Legacy FromTopSallerReportController (R014).</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.TopSellerReport)]
    public Task<IActionResult> TopSeller([FromQuery] SalesReportRequest request) => ReportAsync(SalesReportKind.TopSeller, request);

    /// <summary>Legacy WorstSellerReport (R015).</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.WorstSellerReport)]
    public Task<IActionResult> WorstSeller([FromQuery] SalesReportRequest request) => ReportAsync(SalesReportKind.WorstSeller, request);

    /// <summary>Legacy TimeWiseSaleSummaryReport (R016); FromTime and ToTime as HH:mm.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.TimeWiseSaleReport)]
    public Task<IActionResult> TimeWise([FromQuery] SalesReportRequest request) => ReportAsync(SalesReportKind.TimeWise, request);

    /// <summary>Legacy frmMemberSalesReport (R017): Type Summary or Details.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.MemberSalesReport)]
    public Task<IActionResult> MemberSales([FromQuery] SalesReportRequest request) => ReportAsync(SalesReportKind.MemberSales, request);

    /// <summary>Legacy frmAreaWiseSalesReport (R018): Type Summary or Details.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.AreaWiseSalesReport)]
    public Task<IActionResult> AreaWise([FromQuery] SalesReportRequest request) => ReportAsync(SalesReportKind.AreaWise, request);

    /// <summary>Legacy frmSalesVoidReportContrller (R019).</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.SalesVoidReport)]
    public Task<IActionResult> SalesVoid([FromQuery] SalesReportRequest request) => ReportAsync(SalesReportKind.SalesVoid, request);

    /// <summary>Legacy frmProductionvsSaleReportController (R027).</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.ProductionVsSaleReport)]
    public Task<IActionResult> ProductionVsSale([FromQuery] SalesReportRequest request) => ReportAsync(SalesReportKind.ProductionVsSale, request);

    /// <summary>Legacy frmPaidUnpaidInvoiceReport (R031): InvoiceStatus ALL, PAID or UNPAID.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.PaidUnpaidInvoiceReport)]
    public Task<IActionResult> PaidUnpaid([FromQuery] SalesReportRequest request) => ReportAsync(SalesReportKind.PaidUnpaid, request);

    private async Task<IActionResult> ReportAsync(SalesReportKind kind, SalesReportRequest request)
    {
        var result = await _reports.GetAsync(kind, request, CurrentUserName);
        return result.Succeeded ? Ok(result) : BadRequest(result);
    }
}
