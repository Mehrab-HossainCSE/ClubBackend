using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy ServiceChargeRepositories: ServiceCharge (ID identity, ServiceName nvarchar(50),
/// ServiceChargePercent / ServiceChargeVAT decimal(18,2), CreatedBy, CreatedDate). Bills keep the id (SSummary.ServiceChargeId).
/// </summary>
public class ServiceChargeRepository : IServiceChargeRepository
{
    private static readonly TableReference[] References =
    {
        new("SSummary", "ServiceChargeId", "bills"),
    };

    private readonly IDbConnectionFactory _connectionFactory;

    public ServiceChargeRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<List<ServiceChargeDto>> GetAllAsync()
    {
        const string sql = @"
SELECT ID AS Id, ISNULL(ServiceName, '') AS Name,
       ISNULL(ServiceChargePercent, 0) AS ChargePercent, ISNULL(ServiceChargeVAT, 0) AS VatPercent
FROM   dbo.ServiceCharge
ORDER  BY ID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<ServiceChargeDto>(sql)).ToList();
    }

    public async Task<(SetupSaveStatus Status, int Id)> InsertAsync(ServiceChargeDto charge, string userName)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF EXISTS (SELECT 1 FROM dbo.ServiceCharge WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(ServiceName)) = @Name)
BEGIN ROLLBACK; SELECT 1 AS Status, 0 AS Id; RETURN; END
INSERT INTO dbo.ServiceCharge (ServiceName, ServiceChargePercent, ServiceChargeVAT, CreatedBy, CreatedDate)
VALUES (@Name, @ChargePercent, @VatPercent, @UserName, GETDATE());
DECLARE @Id int = CAST(SCOPE_IDENTITY() AS int);
COMMIT;
SELECT 0 AS Status, @Id AS Id;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id)>(sql,
            new { charge.Name, charge.ChargePercent, charge.VatPercent, UserName = userName });
        return ((SetupSaveStatus)row.Status, row.Id);
    }

    // Update: ServiceName, ServiceChargePercent, ServiceChargeVAT (CreatedBy / CreatedDate stay).
    public async Task<SetupSaveStatus> UpdateAsync(ServiceChargeDto charge)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.ServiceCharge WITH (UPDLOCK, HOLDLOCK) WHERE ID = @Id)
BEGIN ROLLBACK; SELECT 2; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.ServiceCharge WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(ServiceName)) = @Name AND ID <> @Id)
BEGIN ROLLBACK; SELECT 1; RETURN; END
UPDATE dbo.ServiceCharge
SET    ServiceName = @Name, ServiceChargePercent = @ChargePercent, ServiceChargeVAT = @VatPercent
WHERE  ID = @Id;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        return (SetupSaveStatus)await db.QuerySingleAsync<int>(sql, new { charge.Id, charge.Name, charge.ChargePercent, charge.VatPercent });
    }

    public async Task<string?> GetNameAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<string?>("SELECT ISNULL(ServiceName, '') FROM dbo.ServiceCharge WHERE ID = @Id", new { Id = id });
    }

    public async Task<List<UsageCount>> GetUsageAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await SetupSql.CountReferencesAsync(db, References, id);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync("DELETE FROM dbo.ServiceCharge WHERE ID = @Id", new { Id = id }) > 0;
    }
}
