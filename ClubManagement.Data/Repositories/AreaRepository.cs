using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy CLArea: Area (AreaId decimal(18,0), Name nvarchar(100), PrinterName nvarchar(500)).
/// Sales keep the area's name as text (SSummary.Area / Sale.Area), so history is not a reference.
/// </summary>
public class AreaRepository : IAreaRepository
{
    private static readonly TableReference[] References =
    {
        new("TablesSetup", "TableAreaID", "tables"),
        new("ChairBookingDetails", "AreaId", "booked chairs"),
    };

    private readonly IDbConnectionFactory _connectionFactory;

    public AreaRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // SelectAll: Select AreaId, Name as AreaName, PrinterName from Area (plus each area's table count).
    public async Task<List<AreaSetupDto>> GetAllAsync()
    {
        const string sql = @"
SELECT CAST(a.AreaId AS int) AS Id, ISNULL(a.Name, '') AS Name, LTRIM(RTRIM(ISNULL(a.PrinterName, ''))) AS PrinterName,
       (SELECT COUNT(*) FROM dbo.TablesSetup t WHERE t.TableAreaID = a.AreaId) AS TableCount
FROM   dbo.Area a
ORDER  BY a.AreaId";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<AreaSetupDto>(sql)).ToList();
    }

    public async Task<List<string>> GetPrinterNamesAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<string>(SetupSql.PrinterNamesInUse)).ToList();
    }

    // Save: AreaId = GetMaxId("AreaId", "Area"), i.e. MAX(AreaId) + 1, or 1 for the first.
    public async Task<(SetupSaveStatus Status, int Id)> InsertAsync(string name, string printerName)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF EXISTS (SELECT 1 FROM dbo.Area WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(Name)) = @Name)
BEGIN ROLLBACK; SELECT 1 AS Status, 0 AS Id; RETURN; END

DECLARE @Id int = (SELECT CAST(ISNULL(MAX(AreaId), 0) + 1 AS int) FROM dbo.Area WITH (UPDLOCK, HOLDLOCK));
INSERT INTO dbo.Area (AreaId, Name, PrinterName) VALUES (@Id, @Name, @PrinterName);
COMMIT;
SELECT 0 AS Status, @Id AS Id;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id)>(sql, new { Name = name, PrinterName = printerName });
        return ((SetupSaveStatus)row.Status, row.Id);
    }

    // Update: update Area set Name, PrinterName where AreaId.
    public async Task<SetupSaveStatus> UpdateAsync(int id, string name, string printerName)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.Area WITH (UPDLOCK, HOLDLOCK) WHERE AreaId = @Id)
BEGIN ROLLBACK; SELECT 2; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.Area WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(Name)) = @Name AND AreaId <> @Id)
BEGIN ROLLBACK; SELECT 1; RETURN; END

UPDATE dbo.Area SET Name = @Name, PrinterName = @PrinterName WHERE AreaId = @Id;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        return (SetupSaveStatus)await db.QuerySingleAsync<int>(sql, new { Id = id, Name = name, PrinterName = printerName });
    }

    public async Task<string?> GetNameAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<string?>("SELECT Name FROM dbo.Area WHERE AreaId = @Id", new { Id = id });
    }

    public async Task<List<UsageCount>> GetUsageAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await SetupSql.CountReferencesAsync(db, References, id);
    }

    // Delete: Delete from Area where AreaId.
    public async Task<bool> DeleteAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync("DELETE FROM dbo.Area WHERE AreaId = @Id", new { Id = id }) > 0;
    }
}
