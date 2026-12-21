using System.Globalization;
using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;
using static ClubManagement.Models.BackOffice.SalesReportColumnKind;

namespace ClubManagement.Business.Services;

/// <summary>Kitchen Issue Report (legacy R030), using the original procedure and paged HTML report model.</summary>
public class KitchenIssueReportService : IKitchenIssueReportService
{
    private const int FilterMaxLength = 50;

    private readonly IStockReportRepository _reports;
    private readonly IReportHeaderService _header;
    private readonly ISalesReportCache _cache;
    private readonly TimeProvider _clock;

    public KitchenIssueReportService(IStockReportRepository reports, IReportHeaderService header, ISalesReportCache cache, TimeProvider clock)
    {
        _reports = reports;
        _header = header;
        _cache = cache;
        _clock = clock;
    }

    public async Task<Result<List<string>>> GetChallansAsync(KitchenIssueChallansRequest request)
    {
        var error = CheckPeriod(request.FromDate, request.ToDate) ?? CheckKitchen(request.KitchenId);
        if (error is not null)
        {
            return Result<List<string>>.Fail(error);
        }

        return Result<List<string>>.Success(await _reports.GetKitchenIssueChallansAsync(
            request.FromDate!.Value.Date, request.ToDate!.Value.Date, request.KitchenId));
    }

    public async Task<Result<SalesReportPage>> GetAsync(KitchenIssueReportRequest request, string generatedBy)
    {
        var challanNo = string.IsNullOrWhiteSpace(request.ChallanNo) ? KitchenIssueReportRequest.All : request.ChallanNo.Trim();
        var error = CheckPeriod(request.FromDate, request.ToDate)
            ?? CheckKitchen(request.KitchenId)
            ?? CheckSelection(request.GroupId, request.RawMaterialId)
            ?? (challanNo.Length > FilterMaxLength ? "Choose a valid challan number." : null);
        if (error is not null)
        {
            return Result<SalesReportPage>.Fail(error);
        }

        request.ChallanNo = string.Equals(challanNo, KitchenIssueReportRequest.All, StringComparison.OrdinalIgnoreCase)
            ? KitchenIssueReportRequest.All
            : challanNo;
        var from = request.FromDate!.Value.Date;
        var to = request.ToDate!.Value.Date;
        var key = string.Join("|", "KitchenIssue", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), request.KitchenId, request.GroupId,
            request.RawMaterialId, request.ChallanNo);

        return await _cache.PageAsync(_header, key, request.Refresh, async () =>
        {
            var rows = await _reports.GetKitchenIssueReportAsync(request);
            return new SalesReportTable<KitchenIssueReportRow>(rows, new[]
            {
                new SalesReportField<KitchenIssueReportRow>("Challan No", Text, row => row.ChallanNo),
                new SalesReportField<KitchenIssueReportRow>("Issue Date", Date, row => row.IssueDate),
                new SalesReportField<KitchenIssueReportRow>("Kitchen", Text, row => row.DepartmentName),
                new SalesReportField<KitchenIssueReportRow>("Reference", Text, row => row.Ref),
                new SalesReportField<KitchenIssueReportRow>("Raw Material ID", Number, row => row.RawMaterialId),
                new SalesReportField<KitchenIssueReportRow>("Raw Material", Text, row => row.RawMaterialName),
                new SalesReportField<KitchenIssueReportRow>("Unit", Text, row => row.UnitName),
                new SalesReportField<KitchenIssueReportRow>("Expiry Date", Date, row => row.ExpireDate),
                new SalesReportField<KitchenIssueReportRow>("Issue Qty", Decimal4, row => row.IssueQty),
                new SalesReportField<KitchenIssueReportRow>("CPU", Decimal4, row => row.CPU),
                new SalesReportField<KitchenIssueReportRow>("Received Qty", Decimal4, row => row.ReceivedQty),
                new SalesReportField<KitchenIssueReportRow>("Received", Text, row => row.IsReceived ? "Yes" : "No"),
                new SalesReportField<KitchenIssueReportRow>("Received By", Text, row => row.ReceivedBy),
                new SalesReportField<KitchenIssueReportRow>("Received Date", Date, row => row.ReceivedDate),
                new SalesReportField<KitchenIssueReportRow>("Return Qty", Decimal4, row => row.RtnQty),
                new SalesReportField<KitchenIssueReportRow>("Return Date", Date, row => row.RtnDate),
                new SalesReportField<KitchenIssueReportRow>("Entry By", Text, row => row.EntryBy),
                new SalesReportField<KitchenIssueReportRow>("Entry Date", SalesReportColumnKind.DateTime, row => row.EntryDate),
                new SalesReportField<KitchenIssueReportRow>("Issue Note", Text, row => row.IssueNote),
                new SalesReportField<KitchenIssueReportRow>("Received Note", Text, row => row.ReceivedNote),
                new SalesReportField<KitchenIssueReportRow>("Return Note", Text, row => row.RtnNote)
            })
            {
                Title = "Kitchen Issue Report",
                Landscape = true,
                HasGrandTotal = false,
                GeneratedAt = _clock.GetLocalNow().DateTime
            };
        }, request.Page, request.PageSize, request.AllPages, generatedBy);
    }

    private static string? CheckPeriod(DateTime? from, DateTime? to)
    {
        if (from is null) return "Choose the start date.";
        if (to is null) return "Choose the end date.";
        return from.Value.Date > to.Value.Date ? "Start date can't be later than end date." : null;
    }

    private static string? CheckKitchen(int kitchenId) =>
        kitchenId == -1 || kitchenId > 0 ? null : "Choose a kitchen.";

    private static string? CheckSelection(int groupId, int rawMaterialId) =>
        (groupId == -1 || groupId > 0) && (rawMaterialId == -1 || rawMaterialId > 0)
            ? null
            : "Choose a raw material group and raw material.";
}
