using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy SupplierPaymentTypeManagement: PaymentTypeManagement (PaymentTypeID identity, Name nvarchar(50),
/// CreatedBy/UpdatedBy nvarchar(30), CreatedDate/UpdatedDate datetime). Only Name and the audit columns are
/// written; BankCommission, ACC_BankCode and CommissionCode are left as they are.
/// </summary>
public class SupplierPaymentTypeRepository : ISupplierPaymentTypeRepository
{
    private static readonly TableReference[] References =
    {
        new("Supplier", "PaymentTypeID", "suppliers"),
    };

    private readonly IDbConnectionFactory _connectionFactory;

    public SupplierPaymentTypeRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // SelectAll: SELECT ... FROM dbo.PaymentTypeManagement
    public async Task<List<SupplierPaymentTypeDto>> GetAllAsync()
    {
        const string sql = @"
SELECT p.PaymentTypeID AS Id, ISNULL(p.Name, '') AS Name,
       (SELECT COUNT(*) FROM dbo.Supplier s WHERE s.PaymentTypeID = p.PaymentTypeID) AS SupplierCount
FROM dbo.PaymentTypeManagement p
ORDER BY p.PaymentTypeID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<SupplierPaymentTypeDto>(sql)).ToList();
    }

    // Save: duplicate name check, then INSERT (Name, CreatedBy, CreatedDate).
    // (Legacy's INSERT has a missing quote and always fails; the web adds the row it meant to add.)
    public async Task<(SetupSaveStatus Status, int Id)> InsertAsync(string name, string userId)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF EXISTS (SELECT 1 FROM dbo.PaymentTypeManagement WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(Name)) = @Name)
BEGIN ROLLBACK; SELECT 1 AS Status, 0 AS Id; RETURN; END
INSERT INTO dbo.PaymentTypeManagement (Name, CreatedBy, CreatedDate) VALUES (@Name, @UserId, CAST(CAST(GETDATE() AS date) AS datetime));
DECLARE @Id int = CAST(SCOPE_IDENTITY() AS int);
COMMIT;
SELECT 0 AS Status, @Id AS Id;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id)>(sql, new { Name = name, UserId = userId });
        return ((SetupSaveStatus)row.Status, row.Id);
    }

    // Update: duplicate name check (other ids), then Name, UpdatedBy, UpdatedDate.
    // (Legacy sent an empty user and year 0001 here, which SQL Server refuses.)
    public async Task<SetupSaveStatus> UpdateAsync(int id, string name, string userId)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.PaymentTypeManagement WITH (UPDLOCK, HOLDLOCK) WHERE PaymentTypeID = @Id)
BEGIN ROLLBACK; SELECT 2; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.PaymentTypeManagement WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(Name)) = @Name AND PaymentTypeID <> @Id)
BEGIN ROLLBACK; SELECT 1; RETURN; END
UPDATE dbo.PaymentTypeManagement SET Name = @Name, UpdatedBy = @UserId, UpdatedDate = GETDATE() WHERE PaymentTypeID = @Id;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        return (SetupSaveStatus)await db.QuerySingleAsync<int>(sql, new { Id = id, Name = name, UserId = userId });
    }

    public async Task<string?> GetNameAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<string?>(
            "SELECT ISNULL(Name, '') FROM dbo.PaymentTypeManagement WHERE PaymentTypeID = @Id", new { Id = id });
    }

    public async Task<List<UsageCount>> GetUsageAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await SetupSql.CountReferencesAsync(db, References, id);
    }

    // Delete: Delete from PaymentTypeManagement WHERE PaymentTypeID = id
    public async Task<bool> DeleteAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync("DELETE FROM dbo.PaymentTypeManagement WHERE PaymentTypeID = @Id", new { Id = id }) > 0;
    }
}
