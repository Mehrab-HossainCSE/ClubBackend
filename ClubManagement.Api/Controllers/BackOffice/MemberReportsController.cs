using System.Data;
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
[MenuPermission(BackOfficeMenus.MemberReport)]
public sealed class MemberReportsController : ApiControllerBase
{
    private readonly IDbConnectionFactory _connections;
    private readonly IReportHeaderService _header;
    public MemberReportsController(IDbConnectionFactory connections, IReportHeaderService header) { _connections = connections; _header = header; }

    [HttpGet("Categories")]
    public async Task<IActionResult> Categories()
    {
        using var db = _connections.CreateConnection();
        var rows = await db.QueryAsync<string>("SELECT DISTINCT LTRIM(RTRIM(CusCategory)) FROM dbo.Customer WHERE ISNULL(CusCategory,'')<>'' ORDER BY LTRIM(RTRIM(CusCategory))");
        return Ok(rows);
    }

    [HttpGet("Report")]
    public async Task<IActionResult> Report([FromQuery] MemberReportRequest request)
    {
        if (request.Active is not ("ALL" or "YES" or "NO")) return BadRequest("Choose a valid active status.");
        using var db = _connections.CreateConnection();
        var rows = (await db.QueryAsync<MemberReportRow>("dbo.SP_ReportMember",
            new { CusCategory = string.IsNullOrWhiteSpace(request.Category) ? "-1" : request.Category,
                Text = request.Search ?? string.Empty, IsActive = request.Active },
            commandType: CommandType.StoredProcedure, commandTimeout: 120)).ToList();
        if (request.NoImage) foreach (var row in rows) row.Picture = null;
        return Ok(await _header.BuildAsync(rows, CurrentUserName));
    }
}
