using System.Data;
using System.Globalization;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

public class TopupReportRepository : ITopupReportRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public TopupReportRepository(IDbConnectionFactory connectionFactory) => _connectionFactory = connectionFactory;

    public async Task<List<TopupReportUserDto>> GetUsersAsync()
    {
        const string sql = @"
SELECT 'ALL' AS UserId, 'ALL' AS Name
UNION ALL
SELECT userid AS UserId, userid + '-' + ISNULL(LogInName, '') AS Name
FROM dbo.UsersSM
ORDER BY Name;";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<TopupReportUserDto>(sql)).ToList();
    }

    public async Task<List<TopupReportDetailRow>> GetDetailsAsync(DateTime fromDate, DateTime toDate, string userId)
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<TopupReportDetailRow>("dbo.SP_ReportTopupDetails",
            ProcedureParameters(fromDate, toDate, userId), commandType: CommandType.StoredProcedure, commandTimeout: 120)).ToList();
    }

    public async Task<List<RefundReportRow>> GetRefundsAsync(DateTime fromDate, DateTime toDate, string userId)
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<RefundReportRow>("dbo.SP_ReportRefundDetails",
            ProcedureParameters(fromDate, toDate, userId), commandType: CommandType.StoredProcedure, commandTimeout: 120)).ToList();
    }

    public async Task<List<TopupCashCardRow>> GetCashCardAsync(DateTime fromDate, DateTime toDate, string userId)
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<TopupCashCardRow>("dbo.SP_ReportTopupCashCard",
            ProcedureParameters(fromDate, toDate, userId), commandType: CommandType.StoredProcedure, commandTimeout: 120)).ToList();
    }

    private static object ProcedureParameters(DateTime fromDate, DateTime toDate, string userId) => new
    {
        FromDate = fromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        ToDate = toDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        UserId = userId
    };
}
