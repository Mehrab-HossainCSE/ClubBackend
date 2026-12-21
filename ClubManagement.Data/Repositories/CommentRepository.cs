using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy FrmCookingInstruction: CookInstruction (ID identity, Instruction nvarchar(max)), the comments a waiter
/// adds to an order line. Sale lines keep the comment's text (Sale.Instruction), so deleting one changes no history.
/// </summary>
public class CommentRepository : ICommentRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public CommentRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // ResetForm: Select ID, Instruction From CookInstruction
    public async Task<List<CommentDto>> GetAllAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<CommentDto>(
            "SELECT CAST(ID AS int) AS Id, ISNULL(Instruction, '') AS Instruction FROM dbo.CookInstruction ORDER BY ID")).ToList();
    }

    public async Task<(SetupSaveStatus Status, int Id)> InsertAsync(string instruction)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF EXISTS (SELECT 1 FROM dbo.CookInstruction WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(Instruction)) = @Instruction)
BEGIN ROLLBACK; SELECT 1 AS Status, 0 AS Id; RETURN; END
INSERT INTO dbo.CookInstruction (Instruction) VALUES (@Instruction);
DECLARE @Id int = CAST(SCOPE_IDENTITY() AS int);
COMMIT;
SELECT 0 AS Status, @Id AS Id;";
        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, int Id)>(sql, new { Instruction = instruction });
        return ((SetupSaveStatus)row.Status, row.Id);
    }

    public async Task<SetupSaveStatus> UpdateAsync(int id, string instruction)
    {
        const string sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.CookInstruction WITH (UPDLOCK, HOLDLOCK) WHERE ID = @Id)
BEGIN ROLLBACK; SELECT 2; RETURN; END
IF EXISTS (SELECT 1 FROM dbo.CookInstruction WITH (UPDLOCK, HOLDLOCK) WHERE LTRIM(RTRIM(Instruction)) = @Instruction AND ID <> @Id)
BEGIN ROLLBACK; SELECT 1; RETURN; END
UPDATE dbo.CookInstruction SET Instruction = @Instruction WHERE ID = @Id;
COMMIT;
SELECT 0;";
        using var db = _connectionFactory.CreateConnection();
        return (SetupSaveStatus)await db.QuerySingleAsync<int>(sql, new { Id = id, Instruction = instruction });
    }

    public async Task<string?> GetTextAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<string?>("SELECT ISNULL(Instruction, '') FROM dbo.CookInstruction WHERE ID = @Id", new { Id = id });
    }

    public async Task<bool> DeleteAsync(int id)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync("DELETE FROM dbo.CookInstruction WHERE ID = @Id", new { Id = id }) > 0;
    }
}
