using ClubManagement.Models.BackOffice;

namespace ClubManagement.Business.Services;

/// <summary>A generated report: every row, its groups and totals. Kept in the cache; pages are cut from it.</summary>
public abstract class SalesReportTable
{
    public required string Title { get; init; }
    public bool Landscape { get; init; }
    public DateTime GeneratedAt { get; init; }
    public List<SalesReportChart> Charts { get; init; } = new();

    /// <summary>Amounts under the grand total.</summary>
    public List<SalesReportSummaryLine> Summary { get; } = new();
    public abstract int RowCount { get; }

    /// <summary>
    /// Rows firstRow .. firstRow + count - 1 with the headings of the groups they belong to, and the subtotal of each
    /// group that ends there. Subtotals and the grand total always cover all rows, not only the page's.
    /// </summary>
    public abstract void Fill(SalesReportPage page, int firstRow, int count);

    /// <summary>False leaves the grand total out although columns are totalled (a report with one group only).</summary>
    public bool HasGrandTotal { get; init; } = true;

    /// <summary>More rows than this are not sent in one go: the browser can't lay them out for printing.</summary>
    private const int MaxPrintRows = 30_000;

    private const int MinPageSize = 10;
    private const int MaxPageSize = 200;

    /// <summary>The page asked for (the last one when there are fewer), or every row; null when they are too many to print.</summary>
    public SalesReportPage? Cut(int number, int pageSize, bool allPages)
    {
        var canPrintAll = RowCount <= MaxPrintRows;
        if (allPages && !canPrintAll)
        {
            return null;
        }

        var size = allPages ? Math.Max(RowCount, 1) : Math.Clamp(pageSize, MinPageSize, MaxPageSize);
        var pageCount = Math.Max(1, (RowCount + size - 1) / size);
        number = allPages ? 1 : Math.Clamp(number, 1, pageCount);

        var page = new SalesReportPage
        {
            TotalRows = RowCount,
            Page = number,
            PageSize = size,
            PageCount = pageCount,
            CanPrintAll = canPrintAll,
            Summary = Summary,
            Charts = number == 1 ? Charts : new List<SalesReportChart>()
        };
        Fill(page, (number - 1) * size, size);
        return page;
    }

    public string TooLongToPrint => $"This report has {RowCount:N0} rows, too many to print at once. Choose a shorter period.";
}

/// <summary>A column: its heading, format and value; Total adds it up in the subtotals and the grand total.</summary>
public sealed record SalesReportField<T>(string Title, string Kind, Func<T, object?> Value, Func<T, decimal>? Total = null);

/// <summary>A group level: rows with the same key belong together; the report is sorted by the key.</summary>
public sealed record SalesReportGroup<T>(Func<T, string> Key, Func<T, string> Header, Func<T, string> Footer);

public sealed class SalesReportTable<T> : SalesReportTable
{
    private static readonly StringComparer Text = StringComparer.OrdinalIgnoreCase;

    private sealed record Span(int First, int Last, decimal[] Totals);

    private readonly List<T> _rows;
    private readonly IReadOnlyList<SalesReportField<T>> _fields;
    private readonly IReadOnlyList<SalesReportGroup<T>> _groups;

    /// <summary>Per level: the groups in order, and for each row the group it is in.</summary>
    private readonly List<Span>[] _spans;
    private readonly int[][] _spanOfRow;
    private readonly decimal[] _grandTotals;
    private readonly bool _numbered;

    /// <param name="rows">Sorted by the groups here; rows of one group keep the order given.</param>
    /// <param name="numbered">Adds a first column with the row number (legacy RecordNumber).</param>
    public SalesReportTable(IEnumerable<T> rows, IReadOnlyList<SalesReportField<T>> fields, IReadOnlyList<SalesReportGroup<T>>? groups = null, bool numbered = false)
    {
        _fields = fields;
        _groups = groups ?? Array.Empty<SalesReportGroup<T>>();
        _numbered = numbered;
        _rows = Sort(rows);
        _spans = _groups.Select(_ => new List<Span>()).ToArray();
        _spanOfRow = _groups.Select(_ => new int[_rows.Count]).ToArray();
        _grandTotals = new decimal[fields.Count];
        Group();
    }

    public override int RowCount => _rows.Count;

    /// <summary>The heading of the first column when rows are numbered.</summary>
    public string NumberTitle { get; init; } = "SL";

    public override void Fill(SalesReportPage page, int firstRow, int count)
    {
        page.Title = Title;
        page.Landscape = Landscape;
        page.Columns = _fields.Select(f => new SalesReportColumn { Title = f.Title, Kind = f.Kind }).ToList();
        if (_numbered)
        {
            page.Columns.Insert(0, new SalesReportColumn { Title = NumberTitle, Kind = SalesReportColumnKind.Number });
        }
        page.GrandTotal = HasGrandTotal && _fields.Any(f => f.Total is not null) ? TotalCells(_grandTotals) : null;

        var last = Math.Min(firstRow + count, _rows.Count) - 1;
        for (var i = firstRow; i <= last; i++)
        {
            var row = _rows[i];
            for (var level = 0; level < _groups.Count; level++)
            {
                var span = _spans[level][_spanOfRow[level][i]];
                if (span.First == i || i == firstRow)
                {
                    page.Lines.Add(new SalesReportLine
                    {
                        Kind = SalesReportLineKind.Group,
                        Level = level,
                        Label = _groups[level].Header(row),
                        Continued = span.First < i
                    });
                }
            }

            page.Lines.Add(new SalesReportLine { Cells = RowCells(row, i + 1) });

            for (var level = _groups.Count - 1; level >= 0; level--)
            {
                var span = _spans[level][_spanOfRow[level][i]];
                if (span.Last == i)
                {
                    page.Lines.Add(new SalesReportLine
                    {
                        Kind = SalesReportLineKind.Subtotal,
                        Level = level,
                        Label = _groups[level].Footer(row),
                        Cells = TotalCells(span.Totals)
                    });
                }
            }
        }
    }

    private List<T> Sort(IEnumerable<T> rows)
    {
        if (_groups.Count == 0)
        {
            return rows.ToList();
        }
        var sorted = rows.OrderBy(_groups[0].Key, Text); // stable
        for (var level = 1; level < _groups.Count; level++)
        {
            sorted = sorted.ThenBy(_groups[level].Key, Text);
        }
        return sorted.ToList();
    }

    private void Group()
    {
        var keys = new string?[_groups.Count];
        var starts = new int[_groups.Count];
        var totals = _groups.Select(_ => new decimal[_fields.Count]).ToArray();

        void Close(int fromLevel, int last)
        {
            for (var level = fromLevel; level < _groups.Count; level++)
            {
                _spans[level].Add(new Span(starts[level], last, totals[level]));
                totals[level] = new decimal[_fields.Count];
                starts[level] = last + 1;
            }
        }

        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];

            // A new outer group also starts new inner ones.
            var changed = _groups.Count;
            for (var level = _groups.Count - 1; level >= 0; level--)
            {
                var key = _groups[level].Key(row);
                if (!Text.Equals(key, keys[level]))
                {
                    changed = level;
                    keys[level] = key;
                }
            }
            if (i > 0)
            {
                Close(changed, i - 1);
            }

            for (var level = 0; level < _groups.Count; level++)
            {
                _spanOfRow[level][i] = _spans[level].Count;
            }
            for (var f = 0; f < _fields.Count; f++)
            {
                if (_fields[f].Total is { } total)
                {
                    var value = total(row);
                    _grandTotals[f] += value;
                    foreach (var levelTotals in totals)
                    {
                        levelTotals[f] += value;
                    }
                }
            }
        }
        if (_rows.Count > 0)
        {
            Close(0, _rows.Count - 1);
        }
    }

    private object?[] RowCells(T row, int number)
    {
        var offset = _numbered ? 1 : 0;
        var cells = new object?[_fields.Count + offset];
        if (_numbered)
        {
            cells[0] = number;
        }
        for (var f = 0; f < _fields.Count; f++)
        {
            cells[f + offset] = _fields[f].Value(row);
        }
        return cells;
    }

    private object?[] TotalCells(decimal[] totals)
    {
        var offset = _numbered ? 1 : 0;
        var cells = new object?[_fields.Count + offset];
        for (var f = 0; f < _fields.Count; f++)
        {
            cells[f + offset] = _fields[f].Total is null ? null : totals[f];
        }
        return cells;
    }
}
