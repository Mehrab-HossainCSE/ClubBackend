using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>Legacy DepartmentManagement: Department (ID int, DepartmentName, PrinterName, created/updated by and date).</summary>
public class KitchenRepository : IKitchenRepository
{
    /// <summary>
    /// What refers to a kitchen id. Items keep it as text. Tables missing from a database are skipped.
    /// </summary>
    private static readonly TableReference[] References =
    {
        new("Items", "Department", "items", IsText: true),
        new("Options", "KitchenID", "options"),
        new("AddonsSetup", "KitchenID", "add-ons"),
        new("UsersSM", "KitchenId", "users"),
        new("TempSales", "Department", "open order lines"),
        new("Sale", "Department", "sale lines"),
        new("RawMaterialKitchenIssueRcv", "KitchenId", "kitchen issues"),
        new("RawMaterialKitchenReturn", "KitchenId", "kitchen returns"),
    };

    private readonly IDbConnectionFactory _connectionFactory;

    public KitchenRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // GetDepartmentInfo: Select * from [Department] Order by DepartmentName
    public async Task<List<KitchenDto>> GetAllAsync()
    {
        const string sql = @"
SELECT ID AS Id, ISNULL(DepartmentName, '') AS Name, LTRIM(RTRIM(ISNULL(PrinterName, ''))) AS PrinterName
FROM   dbo.Department
ORDER  BY DepartmentName";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<KitchenDto>(sql)).ToList();
    }

    public async Task<List<string>> GetPrinterNamesAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<string>(SetupSql.PrinterNamesInUse)).ToList();
    }

    // btnSave_Click (Save): ID = GetMaxId("ID", "Department", "1000"), i.e. MAX(ID) + 1, or 1000 for the first.
    public async Task<(SetupSaveStatus Status, int Id)> InsertAsync(string name, string printerName, string userName)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF EXISTS (SELECT 1 FROM dbo.Department WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(DepartmentName)) = @Name)
BEGIN ROLLBACK; SELECT 1 AS Status, 0 AS Id; RETURN; END

DECLARE @Id int = (SELECT ISNULL(MAX(ID) + 1, 1000) FROM dbo.Department WITH (UPDLOCK, HOLDLOCK));
DECLARE @Now datetime = GETDATE();
INSERT INTO dbo.Department (ID, DepartmentName, CreatedBy, CreatedDate, UpdatedBy, UpdatedDate, PrinterName)
VALUES (@Id, @Name, @UserName, @Now, @UserName, @Now, @PrinterName);
COMMIT;
SELECT 0 AS Status, @Id AS Id;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id)>(sql, new { Name = name, PrinterName = printerName, UserName = userName });
        return ((SetupSaveStatus)row.Status, row.Id);
    }

    // btnSave_Click (Update): name, printer, UpdatedBy, UpdatedDate.
    public async Task<SetupSaveStatus> UpdateAsync(int id, string name, string printerName, string userName)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.Department WITH (UPDLOCK, HOLDLOCK) WHERE ID = @Id)
BEGIN ROLLBACK; SELECT 2; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.Department WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(DepartmentName)) = @Name AND ID <> @Id)
BEGIN ROLLBACK; SELECT 1; RETURN; END

UPDATE dbo.Department
SET    DepartmentName = @Name, PrinterName = @PrinterName, UpdatedBy = @UserName, UpdatedDate = GETDATE()
WHERE  ID = @Id;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        return (SetupSaveStatus)await db.QuerySingleAsync<int>(sql, new { Id = id, Name = name, PrinterName = printerName, UserName = userName });
    }

    public async Task<List<UsageCount>> GetUsageAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await SetupSql.CountReferencesAsync(db, References, id);
    }

    // btnDelete_Click: delete from Department where id = code
    public async Task<bool> DeleteAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync("DELETE FROM dbo.Department WHERE ID = @Id", new { Id = id }) > 0;
    }

    public async Task<string?> GetNameAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<string?>("SELECT DepartmentName FROM dbo.Department WHERE ID = @Id", new { Id = id });
    }
}
