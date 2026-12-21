using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy VoidReasonRepositories: VoidReason (Id identity, Reason nvarchar(max), CreateBy/CreateDate, UpdateBy/UpdateDate).
/// Voided bills keep the reason's text (SSummary.VoidReason), so deleting one changes no history.
/// </summary>
public class VoidReasonSetupRepository : IVoidReasonSetupRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public VoidReasonSetupRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // SelectAll: SELECT * from VoidReason order by Reason
    public async Task<List<VoidReasonSetupDto>> GetAllAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<VoidReasonSetupDto>(
            "SELECT Id, ISNULL(Reason, '') AS Reason FROM dbo.VoidReason ORDER BY Reason")).ToList();
    }

    public async Task<(SetupSaveStatus Status, int Id)> InsertAsync(string reason, string userName)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF EXISTS (SELECT 1 FROM dbo.VoidReason WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(Reason)) = @Reason)
BEGIN ROLLBACK; SELECT 1 AS Status, 0 AS Id; RETURN; END
INSERT INTO dbo.VoidReason (Reason, CreateBy, CreateDate) VALUES (@Reason, @UserName, GETDATE());
DECLARE @Id int = CAST(SCOPE_IDENTITY() AS int);
COMMIT;
SELECT 0 AS Status, @Id AS Id;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id)>(sql, new { Reason = reason, UserName = userName });
        return ((SetupSaveStatus)row.Status, row.Id);
    }

    // Update: "Reason,UpdateBy,UpdateDate" by Id.
    public async Task<SetupSaveStatus> UpdateAsync(int id, string reason, string userName)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.VoidReason WITH (UPDLOCK, HOLDLOCK) WHERE Id = @Id)
BEGIN ROLLBACK; SELECT 2; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.VoidReason WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(Reason)) = @Reason AND Id <> @Id)
BEGIN ROLLBACK; SELECT 1; RETURN; END
UPDATE dbo.VoidReason SET Reason = @Reason, UpdateBy = @UserName, UpdateDate = GETDATE() WHERE Id = @Id;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        return (SetupSaveStatus)await db.QuerySingleAsync<int>(sql, new { Id = id, Reason = reason, UserName = userName });
    }

    public async Task<string?> GetReasonAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<string?>("SELECT ISNULL(Reason, '') FROM dbo.VoidReason WHERE Id = @Id", new { Id = id });
    }

    public async Task<bool> DeleteAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync("DELETE FROM dbo.VoidReason WHERE Id = @Id", new { Id = id }) > 0;
    }
}
