using System.Data;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>A column that refers to a setup record's id; IsText when the id is kept as text.</summary>
internal sealed record TableReference(string Table, string Column, string Label, bool IsText = false);

/// <summary>SQL that more than one Back Office setup page uses.</summary>
internal static class SetupSql
{
    /// <summary>
    /// Printer names already in use by kitchens (Department) and areas (Area), offered as suggestions:
    /// a browser cannot list installed printers, and the print service prints by these exact names.
    /// </summary>
    public const string PrinterNamesInUse = @"
SELECT DISTINCT LTRIM(RTRIM(PrinterName)) AS PrinterName FROM (
    SELECT PrinterName FROM dbo.Department
    UNION ALL
    SELECT PrinterName FROM dbo.Area
) p
WHERE LTRIM(RTRIM(ISNULL(PrinterName, ''))) <> ''
ORDER BY 1";

    /// <summary>
    /// How many rows of each reference point at the id; only counts above zero. Tables missing from the
    /// database are skipped. Table and column names come from code constants, never from user input.
    /// </summary>
    public static Task<List<UsageCount>> CountReferencesAsync(IDbConnection db, IReadOnlyList<TableReference> references, int id) =>
        CountAsync(db, references, id, id.ToString());

    /// <summary>The same for a record whose id is text (every reference must be IsText).</summary>
    public static Task<List<UsageCount>> CountReferencesAsync(IDbConnection db, IReadOnlyList<TableReference> references, string id) =>
        references.All(r => r.IsText)
            ? CountAsync(db, references, 0, id)
            : throw new ArgumentException("A text id can only be counted in text columns.", nameof(references));

    private static async Task<List<UsageCount>> CountAsync(IDbConnection db, IReadOnlyList<TableReference> references, int id, string idText)
    {
        var existing = (await db.QueryAsync<string>(
                "SELECT name FROM sys.tables WHERE name IN @Names", new { Names = references.Select(r => r.Table).Distinct().ToArray() }))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var parts = references
            .Where(r => existing.Contains(r.Table))
            .Select(r => $"SELECT '{r.Label}' AS Label, COUNT(*) AS Count FROM dbo.[{r.Table}] WHERE [{r.Column}] = " +
                         (r.IsText ? "@IdText" : "@Id"))
            .ToList();
        if (parts.Count == 0)
        {
            return new List<UsageCount>();
        }

        var rows = await db.QueryAsync<(string Label, int Count)>(string.Join(" UNION ALL ", parts), new { Id = id, IdText = idText });
        return rows.Where(r => r.Count > 0)
            .GroupBy(r => r.Label)
            .Select(g => new UsageCount(g.Key, g.Sum(r => r.Count)))
            .ToList();
    }
}
