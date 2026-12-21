using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy CLTablesSetup: TablesSetup (TableID, TableAreaID, TableName nvarchar(250), NoOfChair) and its chairs,
/// which ChairRepository.GenerateChairByTable makes as ChairSetup rows named 1..NoOfChair.
/// The Front Office books chairs in ChairBookingDetails by ChairId, so chairs that are booked right now
/// are never deleted: the chair count can't change and the table can't be deleted while any is booked.
/// </summary>
public class DiningTableRepository : IDiningTableRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public DiningTableRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // SelectAll (with the area name, as the grid's _AreaName), plus chairs booked now.
    public async Task<List<DiningTableDto>> GetAllAsync()
    {
        const string sql = @"
SELECT CAST(t.TableID AS int) AS Id, CAST(t.TableAreaID AS int) AS AreaId, ISNULL(a.Name, '') AS AreaName,
       ISNULL(t.TableName, '') AS Name, ISNULL(t.NoOfChair, 0) AS NoOfChair,
       (SELECT COUNT(*) FROM dbo.ChairBookingDetails b WHERE b.TableId = t.TableID) AS BookedChairs
FROM   dbo.TablesSetup t
LEFT JOIN dbo.Area a ON a.AreaId = t.TableAreaID
ORDER  BY t.TableAreaID, t.TableID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<DiningTableDto>(sql)).ToList();
    }

    public async Task<List<AreaOption>> GetAreasAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<AreaOption>("SELECT CAST(AreaId AS int) AS Id, ISNULL(Name, '') AS Name FROM dbo.Area ORDER BY AreaId")).ToList();
    }

    // Save (new): TableID = GetMaxId("TableID", "TablesSetup"), then GenerateChairByTable.
    public async Task<(DiningTableSaveStatus Status, int Id)> InsertAsync(int areaId, string name, int noOfChair)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.Area WHERE AreaId = @AreaId)
BEGIN ROLLBACK; SELECT 3 AS Status, 0 AS Id; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.TablesSetup WITH (UPDLOCK, HOLDLOCK) WHERE TableAreaID = @AreaId AND LTRIM(RTRIM(TableName)) = @Name)
BEGIN ROLLBACK; SELECT 1 AS Status, 0 AS Id; RETURN; END

DECLARE @Id int = (SELECT CAST(ISNULL(MAX(TableID), 0) + 1 AS int) FROM dbo.TablesSetup WITH (UPDLOCK, HOLDLOCK));
INSERT INTO dbo.TablesSetup (TableID, TableAreaID, TableName, NoOfChair) VALUES (@Id, @AreaId, @Name, @NoOfChair);
DELETE FROM dbo.ChairSetup WHERE TableId = @Id;
INSERT INTO dbo.ChairSetup (TableId, ChairName)
SELECT @Id, CAST(n AS nvarchar(10)) FROM (SELECT TOP (@NoOfChair) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n FROM sys.all_objects) x;
COMMIT;
SELECT 0 AS Status, @Id AS Id;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id)>(sql, new { AreaId = areaId, Name = name, NoOfChair = noOfChair });
        return ((DiningTableSaveStatus)row.Status, row.Id);
    }

    // Save (edit): update TablesSetup set TableAreaID, TableName, NoOfChair; chairs made again only when the count changes.
    public async Task<DiningTableSaveStatus> UpdateAsync(int id, int areaId, string name, int noOfChair)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
DECLARE @OldChairs int, @Chairs int;
SELECT @OldChairs = ISNULL(NoOfChair, 0) FROM dbo.TablesSetup WITH (UPDLOCK, HOLDLOCK) WHERE TableID = @Id;
IF @@ROWCOUNT = 0
BEGIN ROLLBACK; SELECT 2; RETURN; END
IF NOT EXISTS (SELECT 1 FROM dbo.Area WHERE AreaId = @AreaId)
BEGIN ROLLBACK; SELECT 3; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.TablesSetup WITH (UPDLOCK, HOLDLOCK) WHERE TableAreaID = @AreaId AND LTRIM(RTRIM(TableName)) = @Name AND TableID <> @Id)
BEGIN ROLLBACK; SELECT 1; RETURN; END

SELECT @Chairs = COUNT(*) FROM dbo.ChairSetup WITH (UPDLOCK, HOLDLOCK) WHERE TableId = @Id;
IF @OldChairs <> @NoOfChair OR @Chairs <> @NoOfChair
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.ChairBookingDetails WHERE TableId = @Id)
    BEGIN ROLLBACK; SELECT 4; RETURN; END
    DELETE FROM dbo.ChairSetup WHERE TableId = @Id;
    INSERT INTO dbo.ChairSetup (TableId, ChairName)
    SELECT @Id, CAST(n AS nvarchar(10)) FROM (SELECT TOP (@NoOfChair) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n FROM sys.all_objects) x;
END

UPDATE dbo.TablesSetup SET TableAreaID = @AreaId, TableName = @Name, NoOfChair = @NoOfChair WHERE TableID = @Id;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        return (DiningTableSaveStatus)await db.QuerySingleAsync<int>(sql, new { Id = id, AreaId = areaId, Name = name, NoOfChair = noOfChair });
    }

    public async Task<string?> GetNameAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<string?>("SELECT ISNULL(TableName, '') FROM dbo.TablesSetup WHERE TableID = @Id", new { Id = id });
    }

    public async Task<int> GetBookedChairsAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.ChairBookingDetails WHERE TableId = @Id", new { Id = id });
    }

    // btnDelete_Click: delete from TablesSetup where TableID (its chairs go with it; legacy left them behind).
    public async Task<bool> DeleteAsync(int id)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF EXISTS (SELECT 1 FROM dbo.ChairBookingDetails WITH (UPDLOCK, HOLDLOCK) WHERE TableId = @Id)
BEGIN ROLLBACK; SELECT 0; RETURN; END
DELETE FROM dbo.ChairSetup WHERE TableId = @Id;
DELETE FROM dbo.TablesSetup WHERE TableID = @Id;
DECLARE @Rows int = @@ROWCOUNT;
COMMIT;
SELECT @Rows;";
        using var db = _connectionFactory.CreateConnection();
        return await db.QuerySingleAsync<int>(sql, new { Id = id }) > 0;
    }
}
