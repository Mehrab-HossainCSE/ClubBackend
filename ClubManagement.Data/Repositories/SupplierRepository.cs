using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy FrmSupplierEntry: Supplier, plus the supplier's QuickBooks vendor name in QBVendors
/// (matched by CompanyName = supplier name, trimmed, as legacy's list query joins them).
/// </summary>
public class SupplierRepository : ISupplierRepository
{
    /// <summary>What refers to a supplier id. Tables missing from a database are skipped.</summary>
    private static readonly TableReference[] References =
    {
        new("RMPurchaseOrderSummary", "SupID", "purchase orders"),
        new("RMRequisitionOrderSummary", "SupID", "requisition orders"),
        new("RawMaterialReceivingSummary", "SupplierID", "receiving challans"),
        new("RawMaterialReceiving", "SupId", "received items"),
        new("RawMaterialReturn", "SupId", "returned items"),
        new("RawMaterialDML", "SupId", "damage and lost items"),
        new("TempRawMeterialReceiving", "SupId", "unsaved receiving lines"),
        new("TempRawMaterialReturn", "SupId", "unsaved return lines"),
        new("TempRawMaterialDML", "SupId", "unsaved damage lines"),
        new("AC_RawMaterialReceivingSummary", "SupplierID", "receiving challans", IsText: true),
        new("AC_RawMaterialStock", "SupID", "stock rows", IsText: true),
        new("RawMeterialReceiving", "SupId", "received items", IsText: true),
        new("TempRMPurchaseOrder", "SupID", "unsaved purchase order lines", IsText: true),
        new("TempRMRequisitionOrder", "SupID", "unsaved requisition lines", IsText: true),
    };

    private readonly IDbConnectionFactory _connectionFactory;

    public SupplierRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // SelectAll: legacy joins the types with INNER JOIN; LEFT JOIN here so no supplier drops out of the list.
    public async Task<List<SupplierDto>> GetAllAsync()
    {
        const string sql = @"
SELECT s.SupplierID AS Id,
       ISNULL(s.SupplierTypeID, 0) AS SupplierTypeId, ISNULL(t.SupplierTypeName, '') AS SupplierTypeName,
       ISNULL(s.SupplierName, '') AS Name, ISNULL(s.AccountCode, '') AS AccountCode, ISNULL(s.Address, '') AS Address,
       ISNULL(s.Phone, '') AS Phone, ISNULL(s.Email, '') AS Email, ISNULL(s.ContactPerson, '') AS ContactPerson,
       ISNULL(CONVERT(char(10), s.DOE, 23), '') AS Doe,
       ISNULL(s.PaymentTypeID, 0) AS PaymentTypeId, ISNULL(p.Name, '') AS PaymentTypeName,
       ISNULL(v.VendorName, '') AS QbAccountName
FROM dbo.Supplier s
LEFT JOIN dbo.SupplierType t ON t.SupplierTypeID = s.SupplierTypeID
LEFT JOIN dbo.PaymentTypeManagement p ON p.PaymentTypeID = s.PaymentTypeID
OUTER APPLY (SELECT TOP (1) q.VendorName FROM dbo.QBVendors q
             WHERE LTRIM(RTRIM(q.CompanyName)) = LTRIM(RTRIM(s.SupplierName))) v
ORDER BY s.SupplierName";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<SupplierDto>(sql)).ToList();
    }

    public async Task<List<SetupOptionDto>> GetSupplierTypesAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<SetupOptionDto>(
            "SELECT SupplierTypeID AS Id, ISNULL(SupplierTypeName, '') AS Name FROM dbo.SupplierType ORDER BY SupplierTypeID")).ToList();
    }

    public async Task<List<SetupOptionDto>> GetPaymentTypesAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<SetupOptionDto>(
            "SELECT PaymentTypeID AS Id, ISNULL(Name, '') AS Name FROM dbo.PaymentTypeManagement ORDER BY PaymentTypeID")).ToList();
    }

    /// <summary>
    /// btnSave_Click in one transaction: the type and payment type must exist, the name must be unused by
    /// another supplier, then Supplier is inserted or updated and QBVendors is updated or inserted for the name.
    /// Update writes the same columns as legacy (no UpdateBy/UpdateDate).
    /// </summary>
    public async Task<(SupplierSaveStatus Status, int Id)> SaveAsync(SupplierDto supplier, DateTime doe, string userId)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF @Id > 0 AND NOT EXISTS (SELECT 1 FROM dbo.Supplier WITH (UPDLOCK, HOLDLOCK) WHERE SupplierID = @Id)
BEGIN ROLLBACK; SELECT 2 AS Status, 0 AS Id; RETURN; END
IF NOT EXISTS (SELECT 1 FROM dbo.SupplierType WITH (HOLDLOCK) WHERE SupplierTypeID = @SupplierTypeId)
BEGIN ROLLBACK; SELECT 3 AS Status, 0 AS Id; RETURN; END
IF NOT EXISTS (SELECT 1 FROM dbo.PaymentTypeManagement WITH (HOLDLOCK) WHERE PaymentTypeID = @PaymentTypeId)
BEGIN ROLLBACK; SELECT 4 AS Status, 0 AS Id; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.Supplier WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(SupplierName)) = @Name AND SupplierID <> @Id)
BEGIN ROLLBACK; SELECT 1 AS Status, 0 AS Id; RETURN; END

IF @Id > 0
    UPDATE dbo.Supplier
    SET SupplierTypeID = @SupplierTypeId, SupplierName = @Name, AccountCode = @AccountCode, Address = @Address, Phone = @Phone,
        Email = @Email, ContactPerson = @ContactPerson, DOE = @Doe, PaymentTypeID = @PaymentTypeId
    WHERE SupplierID = @Id;
ELSE
BEGIN
    INSERT INTO dbo.Supplier (SupplierTypeID, SupplierName, AccountCode, Address, Phone, Email, ContactPerson, DOE, PaymentTypeID, CreateBy, CreateDate)
    VALUES (@SupplierTypeId, @Name, @AccountCode, @Address, @Phone, @Email, @ContactPerson, @Doe, @PaymentTypeId, @UserId, CAST(GETDATE() AS date));
    SET @Id = CAST(SCOPE_IDENTITY() AS int);
END

-- QBDataRepositories.UpdateOrInsert, matching the company name exactly (legacy's LIKE '%name%' test
-- skipped the insert whenever another vendor's name contained this one).
UPDATE dbo.QBVendors SET VendorName = @QbAccountName WHERE LTRIM(RTRIM(CompanyName)) = @Name;
IF @@ROWCOUNT = 0
    INSERT INTO dbo.QBVendors (VendorName, CompanyName) VALUES (@QbAccountName, @Name);
COMMIT;
SELECT 0 AS Status, @Id AS Id;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id)>(sql, new
        {
            Id = supplier.Id,
            supplier.SupplierTypeId,
            supplier.Name,
            supplier.AccountCode,
            supplier.Address,
            supplier.Phone,
            supplier.Email,
            supplier.ContactPerson,
            Doe = doe,
            supplier.PaymentTypeId,
            supplier.QbAccountName,
            UserId = userId,
        });
        return ((SupplierSaveStatus)row.Status, row.Id);
    }

    public async Task<string?> GetNameAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<string?>("SELECT ISNULL(SupplierName, '') FROM dbo.Supplier WHERE SupplierID = @Id", new { Id = id });
    }

    public async Task<List<UsageCount>> GetUsageAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await SetupSql.CountReferencesAsync(db, References, id);
    }

    // btnDelete_Click: Delete from Supplier WHERE SupplierID = id (QBVendors is left as legacy leaves it).
    public async Task<bool> DeleteAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync("DELETE FROM dbo.Supplier WHERE SupplierID = @Id", new { Id = id }) > 0;
    }
}
