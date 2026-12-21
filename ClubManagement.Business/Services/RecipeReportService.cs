using System.Globalization;
using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;
using static ClubManagement.Models.BackOffice.SalesReportColumnKind;

namespace ClubManagement.Business.Services;

/// <summary>Recipe Report (legacy R029), paged using the same HTML report model as Sales Report.</summary>
public class RecipeReportService : IRecipeReportService
{
    private readonly IRecipeRepository _recipes;
    private readonly IReportHeaderService _header;
    private readonly ISalesReportCache _cache;
    private readonly TimeProvider _clock;

    public RecipeReportService(IRecipeRepository recipes, IReportHeaderService header, ISalesReportCache cache, TimeProvider clock)
    {
        _recipes = recipes;
        _header = header;
        _cache = cache;
        _clock = clock;
    }

    public async Task<Result<SalesReportPage>> GetAsync(RecipeReportRequest request, string generatedBy)
    {
        var categoryId = ReadFilter(request.CategoryId);
        var itemId = ReadFilter(request.ItemId);
        if (categoryId.Length > 50 || itemId.Length > 20)
            return Result<SalesReportPage>.Fail("One or more filters are not valid.");

        var key = $"RecipeReport|{categoryId}|{itemId}";
        return await _cache.PageAsync(
            _header,
            key,
            request.Refresh,
            async () =>
            {
                var rows = await _recipes.GetItemRecipeReportAsync(categoryId, itemId);
                return new SalesReportTable<RecipeReportRow>(
                    rows,
                    new[]
                    {
                        new SalesReportField<RecipeReportRow>("Item ID", Text, row => row.ItemId),
                        new SalesReportField<RecipeReportRow>("Item", Text, row => row.ItemName),
                        new SalesReportField<RecipeReportRow>("Standard Qty", Decimal4, row => row.StandardQty),
                        new SalesReportField<RecipeReportRow>("Element Code", Text, row => row.ElementCode),
                        new SalesReportField<RecipeReportRow>("Element", Text, row => row.ElementName),
                        new SalesReportField<RecipeReportRow>("Recipe Qty", Decimal4, row => row.RecipeQty),
                        new SalesReportField<RecipeReportRow>("Unit", Text, row => row.UnitName),
                        new SalesReportField<RecipeReportRow>("Element Type", Text, row => row.ElementType),
                        new SalesReportField<RecipeReportRow>("CPU", Decimal4, row => row.CPU),
                        new SalesReportField<RecipeReportRow>("Cost", Money, row => row.Cost),
                        new SalesReportField<RecipeReportRow>("Sales %", Decimal4, row => row.SalesPercent),
                        new SalesReportField<RecipeReportRow>("Other %", Decimal4, row => row.OtherPercent)
                    })
                {
                    Title = "Recipe Report",
                    Landscape = true,
                    HasGrandTotal = false,
                    GeneratedAt = _clock.GetLocalNow().DateTime
                };
            },
            request.Page,
            request.PageSize,
            request.AllPages,
            generatedBy);
    }

    private static string ReadFilter(string? value)
    {
        var filter = string.IsNullOrWhiteSpace(value) ? RecipeReportRequest.All : value.Trim();
        return string.Equals(filter, RecipeReportRequest.All, StringComparison.OrdinalIgnoreCase)
            ? RecipeReportRequest.All
            : filter;
    }
}
