using System.Data;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>Legacy PrinterManagement: Area.PrinterName, which invoices print on.</summary>
public class PrinterSetupRepository : IPrinterSetupRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public PrinterSetupRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // AreaRepositories.SelectAll: Select AreaId, Name as AreaName, PrinterName from Area (in AreaId order here).
    public async Task<List<AreaPrinterDto>> GetAreasAsync()
    {
        const string sql = @"
SELECT CAST(AreaId AS int) AS AreaId, ISNULL(Name, '') AS Name, LTRIM(RTRIM(ISNULL(PrinterName, ''))) AS PrinterName
FROM   dbo.Area
ORDER  BY AreaId";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<AreaPrinterDto>(sql)).ToList();
    }

    public async Task<List<string>> GetPrinterNamesAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<string>(SetupSql.PrinterNamesInUse)).ToList();
    }

    // btnSave_Click: update Area set PrinterName = ... (legacy by Name, one batch); here by AreaId, in one transaction.
    public async Task<bool> SaveAsync(IReadOnlyList<AreaPrinterRequest> areas)
    {
        using var db = _connectionFactory.CreateConnection();
        if (db.State != ConnectionState.Open) db.Open();
        using var tx = db.BeginTransaction();
        foreach (var area in areas)
        {
            var rows = await db.ExecuteAsync(
                "UPDATE dbo.Area SET PrinterName = @PrinterName WHERE AreaId = @AreaId", area, tx);
            if (rows == 0)
            {
                tx.Rollback();
                return false;
            }
        }
        tx.Commit();
        return true;
    }
}
