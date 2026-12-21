using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy QBDataRepositories / SorolDataRepositories GetAccounts and UpdateAccounts: QBAccounts and SorolAccounts
/// hold one row of {Key}Code / {Key}Title columns (nvarchar(max)). Column names come from AccountsLayout, never from input.
/// </summary>
public class AccountsSetupRepository : IAccountsSetupRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public AccountsSetupRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<Dictionary<string, string>> GetAsync(AccountsSystem system)
    {
        var columns = Columns(system);
        var sql = $"SELECT TOP 1 {string.Join(", ", columns.Select(c => $"ISNULL([{c}], '') AS [{c}]"))} FROM dbo.[{AccountsLayout.Table(system)}]";
        using var db = _connectionFactory.CreateConnection();
        var row = (IDictionary<string, object>?)await db.QueryFirstOrDefaultAsync(sql);
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (row is not null)
        {
            foreach (var column in columns)
                values[column] = row[column]?.ToString() ?? string.Empty;
        }
        return values;
    }

    // IF NOT EXISTS (SELECT 1 FROM table) INSERT ... ELSE UPDATE ... (every row, as legacy; there is one).
    public async Task SaveAsync(AccountsSystem system, IReadOnlyDictionary<string, string> values)
    {
        var columns = Columns(system);
        var table = AccountsLayout.Table(system);
        var parameters = new DynamicParameters();
        for (var i = 0; i < columns.Count; i++)
            parameters.Add($"p{i}", values.TryGetValue(columns[i], out var v) ? v : string.Empty);

        var sql = $@"
SET XACT_ABORT ON;
BEGIN TRAN;
IF NOT EXISTS (SELECT 1 FROM dbo.[{table}] WITH (UPDLOCK, HOLDLOCK))
    INSERT INTO dbo.[{table}] ({string.Join(", ", columns.Select(c => $"[{c}]"))})
    VALUES ({string.Join(", ", columns.Select((_, i) => $"@p{i}"))});
ELSE
    UPDATE dbo.[{table}] SET {string.Join(", ", columns.Select((c, i) => $"[{c}] = @p{i}"))};
COMMIT;";
        using var db = _connectionFactory.CreateConnection();
        await db.ExecuteAsync(sql, parameters);
    }

    private static List<string> Columns(AccountsSystem system) =>
        AccountsLayout.For(system)
            .SelectMany(g => g.Accounts)
            .SelectMany(a => new[] { a.Key + "Code", a.Key + "Title" })
            .ToList();
}
