using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

public static class SalesReportPaging
{
    /// <summary>
    /// The part of the report asked for, with the company heading. The rows are read once and kept for a while under
    /// <paramref name="key"/>, which must name the report and every filter; <paramref name="refresh"/> reads them again.
    /// </summary>
    public static async Task<Result<SalesReportPage>> PageAsync(this ISalesReportCache cache, IReportHeaderService header, string key, bool refresh,
        Func<Task<SalesReportTable>> build, int number, int pageSize, bool allPages, string generatedBy)
    {
        var table = refresh ? null : cache.Get(key);
        if (table is null)
        {
            table = await build();
            cache.Set(key, table);
        }
        var page = table.Cut(number, pageSize, allPages);
        if (page is null)
        {
            return Result<SalesReportPage>.Fail(table.TooLongToPrint);
        }
        await header.FillAsync(page, generatedBy);
        page.GeneratedAt = table.GeneratedAt; // when the rows were read, not when this page was asked for
        return Result<SalesReportPage>.Success(page);
    }
}
