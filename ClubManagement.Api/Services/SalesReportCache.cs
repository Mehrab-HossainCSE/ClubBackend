using ClubManagement.Business.Interfaces;
using ClubManagement.Business.Services;
using Microsoft.Extensions.Caching.Memory;

namespace ClubManagement.Api.Services;

/// <summary>
/// Generated sales reports, kept 10 minutes after their last use and limited by the number of rows held.
/// A report that doesn't fit is simply not kept: its pages then read the database each time.
/// </summary>
public sealed class SalesReportCache : ISalesReportCache, IDisposable
{
    private const int MaxRows = 600_000;
    private static readonly TimeSpan KeepFor = TimeSpan.FromMinutes(10);

    private readonly MemoryCache _cache = new(new MemoryCacheOptions { SizeLimit = MaxRows });

    public SalesReportTable? Get(string key) => _cache.Get<SalesReportTable>(key);

    public void Set(string key, SalesReportTable table) =>
        _cache.Set(key, table, new MemoryCacheEntryOptions { SlidingExpiration = KeepFor, Size = table.RowCount + 1 });

    public void Dispose() => _cache.Dispose();
}
