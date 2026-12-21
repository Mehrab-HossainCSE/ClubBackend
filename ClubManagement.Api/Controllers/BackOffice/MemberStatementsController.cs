using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Reports > Member Contribution Report and Email Member Ledger.</summary>
[Authorize(Policy = AppModules.BackOffice)]
public class MemberStatementsController : ApiControllerBase
{
    private readonly IMemberStatementService _statements;

    public MemberStatementsController(IMemberStatementService statements)
    {
        _statements = statements;
    }

    /// <summary>Legacy frmMemberContributionReport (R022).</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.MemberContributionReport)]
    public async Task<IActionResult> Contribution([FromQuery] MemberContributionRequest request) =>
        Answer(await _statements.GetContributionAsync(request, CurrentUserName));

    /// <summary>The master members, and whether the server can send mail.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.EmailMemberLedger)]
    public async Task<ActionResult<MemberLedgerEmailLookups>> Lookups() => Ok(await _statements.GetLookupsAsync());

    /// <summary>The e-mail address the chosen member's ledger goes to.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.EmailMemberLedger)]
    public async Task<IActionResult> Recipient([FromQuery] string? memberId) => Answer(await _statements.GetRecipientAsync(memberId ?? string.Empty));

    /// <summary>Legacy frmMemberLedgerReportEmail (R023) with Preview ticked: Type Summary or Details.</summary>
    [HttpGet]
    [MenuPermission(BackOfficeMenus.EmailMemberLedger)]
    public async Task<IActionResult> Ledger([FromQuery] MemberLedgerEmailRequest request) =>
        Answer(await _statements.GetLedgerAsync(request, CurrentUserName));

    /// <summary>Mails the report to the member as a PDF (legacy without Preview).</summary>
    [HttpPost]
    [MenuPermission(BackOfficeMenus.EmailMemberLedger)]
    public async Task<IActionResult> SendLedger([FromBody] SendMemberLedgerRequest request, CancellationToken cancellationToken) =>
        Answer(await _statements.SendLedgerAsync(request, cancellationToken));

    private IActionResult Answer(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
