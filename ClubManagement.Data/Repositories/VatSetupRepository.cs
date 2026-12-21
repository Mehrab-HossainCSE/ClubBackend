using ClubManagement.Data.Interfaces;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>Legacy FrmVATSetup: GlobalSetup holds one row; only VATPrcnt is written.</summary>
public class VatSetupRepository : IVatSetupRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public VatSetupRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // GetVATPercent: Select [VATPrcnt] from [GlobalSetup] (first row)
    public async Task<decimal?> GetAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<decimal?>("SELECT TOP 1 VATPrcnt FROM dbo.GlobalSetup");
    }

    // btnSave_Click: update every row (no WHERE, as legacy), else insert.
    public async Task SaveAsync(decimal vatPercent)
    {
        const string sql = @"
IF EXISTS (SELECT 1 FROM dbo.GlobalSetup)
    UPDATE dbo.GlobalSetup SET VATPrcnt = @VatPercent;
ELSE
    INSERT INTO dbo.GlobalSetup (VATPrcnt) VALUES (@VatPercent);";
        using var db = _connectionFactory.CreateConnection();
        await db.ExecuteAsync(sql, new { VatPercent = vatPercent });
    }
}
