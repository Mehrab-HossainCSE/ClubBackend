using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Reports > Member Balance Report, Merged Invoice Print, Reconciliation comparison Report, QB Log Report and SMS Log Report.</summary>
[Authorize(Policy = AppModules.BackOffice)]
public class OtherReportsController : ApiControllerBase
{
    private readonly IOtherReportService _reports;

    public OtherReportsController(IOtherReportService reports)
    {
        _reports = reports;
    }

    [HttpGet]
    [MenuPermission(BackOfficeMenus.MemberBalanceReport)]
    public async Task<ActionResult<MemberBalanceLookups>> MemberBalanceLookups() => Ok(await _reports.GetMemberBalanceLookupsAsync());

    /// <summary>Legacy frmMemberBalanceReport (R024).</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.MemberBalanceReport)]
    public async Task<IActionResult> MemberBalance([FromQuery] MemberBalanceRequest request) =>
        Answer(await _reports.GetMemberBalanceAsync(request, CurrentUserName));

    /// <summary>Legacy frmMergedInvoiceReprint (R025), Load: the unpaid invoices to choose from.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.MergedInvoicePrint)]
    public async Task<IActionResult> UnpaidInvoices([FromQuery] string? cardNo, [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate) =>
        Answer(await _reports.GetUnpaidInvoicesAsync(cardNo, fromDate, toDate));

    /// <summary>Legacy frmMergedInvoiceReprint, View. A POST because the list of invoices can be long; it changes nothing.</summary>
    [HttpPost]
    [MenuPermission(BackOfficeMenus.MergedInvoicePrint)]
    public async Task<IActionResult> MergedInvoice([FromBody] MergedInvoiceRequest request) =>
        Answer(await _reports.GetMergedInvoiceAsync(request, CurrentUserName));

    /// <summary>Every stock reconciliation, latest first.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.ReconciliationComparisonReport)]
    public async Task<ActionResult<List<ReconciliationOption>>> Reconciliations() => Ok(await _reports.GetReconciliationsAsync());

    /// <summary>Legacy frmReconciliationComparisonController (R028).</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.ReconciliationComparisonReport)]
    public async Task<IActionResult> ReconciliationComparison([FromQuery] ReconciliationComparisonRequest request) =>
        Answer(await _reports.GetReconciliationComparisonAsync(request, CurrentUserName));

    /// <summary>Legacy frmQBLogReport (R032): Details, or Summary.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.QbLogReport)]
    public async Task<IActionResult> QbLog([FromQuery] QbLogRequest request) => Answer(await _reports.GetQbLogAsync(request, CurrentUserName));

    [HttpGet]
    [MenuPermission(BackOfficeMenus.SmsLogReport)]
    public async Task<ActionResult<List<MemberLedgerEmailMember>>> MessageLogMembers() => Ok(await _reports.GetMembersAsync());

    /// <summary>Legacy frmSMSLogReport (R034): SMS LOG, or EMAIL LOG.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.SmsLogReport)]
    public async Task<IActionResult> MessageLog([FromQuery] MessageLogRequest request) =>
        Answer(await _reports.GetMessageLogAsync(request, CurrentUserName));

    private IActionResult Answer(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
