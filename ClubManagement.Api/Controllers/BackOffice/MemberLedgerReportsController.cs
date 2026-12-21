using System.Data;
using System.Globalization;
using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Data;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.MemberLedgerReport)]
public sealed class MemberLedgerReportsController : ApiControllerBase
{
    private readonly IDbConnectionFactory _connections;
    private readonly IReportHeaderService _header;
    public MemberLedgerReportsController(IDbConnectionFactory connections, IReportHeaderService header) { _connections = connections; _header = header; }

    [HttpGet("Members")]
    public async Task<IActionResult> Members()
    {
        const string sql = @"SELECT PrvCusID, LTRIM(RTRIM(ISNULL(CusName,''))) AS CusName,
ISNULL(MembershipNO,'') AS MembershipNO, ISNULL(CardNo,'') AS CardNo
FROM dbo.Customer WHERE IsMasterMember=1 AND PrvCusID IS NOT NULL AND PrvCusID<>'' ORDER BY CusName";
        using var db = _connections.CreateConnection();
        return Ok(await db.QueryAsync<MemberLedgerReportMember>(sql));
    }

    [HttpGet("Report")]
    public async Task<IActionResult> Report([FromQuery] MemberLedgerReportRequest request)
    {
        if (request.FromDate == default || request.ToDate == default) return BadRequest("Choose a start and end date.");
        if (request.FromDate.Date > request.ToDate.Date) return BadRequest("Start date cannot be after end date.");
        using var db = _connections.CreateConnection();
        var rows = (await db.QueryAsync<MemberLedgerReportRow>("dbo.SP_ReportCustomerLedger",
            new { CustomerId = string.IsNullOrWhiteSpace(request.CustomerId) ? "ALL" : request.CustomerId,
                FromDate = request.FromDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
                ToDate = request.ToDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture), CardID = request.CardNo ?? string.Empty },
            commandType: CommandType.StoredProcedure, commandTimeout: 120)).ToList();
        return Ok(await _header.BuildAsync(rows, CurrentUserName));
    }
}
