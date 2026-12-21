using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

public class TopupReportService : ITopupReportService
{
    private readonly ITopupReportRepository _reports;
    private readonly IReportHeaderService _header;

    public TopupReportService(ITopupReportRepository reports, IReportHeaderService header)
    {
        _reports = reports;
        _header = header;
    }

    public Task<List<TopupReportUserDto>> GetUsersAsync() => _reports.GetUsersAsync();

    public async Task<Result<ReportResponse<RefundReportRow>>> GetRefundsAsync(TopupReportRequest request, string generatedBy)
    {
        var error = await ValidateAsync(request);
        if (error is not null) return Result<ReportResponse<RefundReportRow>>.Fail(error);
        var rows = await _reports.GetRefundsAsync(request.FromDate!.Value.Date, request.ToDate!.Value.Date, NormalizeUserId(request.UserId));
        return Result<ReportResponse<RefundReportRow>>.Success(await _header.BuildAsync(rows, generatedBy));
    }

    public async Task<Result<ReportResponse<TopupReportDetailRow>>> GetDetailsAsync(TopupReportRequest request, string generatedBy)
    {
        var error = await ValidateAsync(request);
        if (error is not null) return Result<ReportResponse<TopupReportDetailRow>>.Fail(error);

        var rows = await _reports.GetDetailsAsync(request.FromDate!.Value.Date, request.ToDate!.Value.Date, NormalizeUserId(request.UserId));
        return Result<ReportResponse<TopupReportDetailRow>>.Success(await _header.BuildAsync(rows, generatedBy));
    }

    public async Task<Result<ReportResponse<TopupReportSummaryRow>>> GetSummaryAsync(TopupReportRequest request, string generatedBy)
    {
        var error = await ValidateAsync(request);
        if (error is not null) return Result<ReportResponse<TopupReportSummaryRow>>.Fail(error);

        var details = await _reports.GetDetailsAsync(request.FromDate!.Value.Date, request.ToDate!.Value.Date, NormalizeUserId(request.UserId));
        var rows = details
            .GroupBy(row => new
            {
                UserId = (row.UpdateBy ?? string.Empty).Trim(),
                UserName = string.IsNullOrWhiteSpace(row.username) ? (row.LogInName ?? string.Empty).Trim() : row.username.Trim()
            })
            .Select(group => new TopupReportSummaryRow
            {
                UserId = group.Key.UserId,
                UserName = group.Key.UserName,
                TopupCount = group.Count(),
                TotalAmount = group.Sum(row => row.Amount)
            })
            .OrderBy(row => row.UserName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.UserId, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return Result<ReportResponse<TopupReportSummaryRow>>.Success(await _header.BuildAsync(rows, generatedBy));
    }

    public async Task<Result<ReportResponse<TopupCashCardRow>>> GetCashCardAsync(TopupReportRequest request, string generatedBy)
    {
        var error = await ValidateAsync(request);
        if (error is not null) return Result<ReportResponse<TopupCashCardRow>>.Fail(error);

        var rows = await _reports.GetCashCardAsync(request.FromDate!.Value.Date, request.ToDate!.Value.Date, NormalizeUserId(request.UserId));
        return Result<ReportResponse<TopupCashCardRow>>.Success(await _header.BuildAsync(rows, generatedBy));
    }

    private async Task<string?> ValidateAsync(TopupReportRequest request)
    {
        if (request.FromDate is null) return "Choose the start date.";
        if (request.ToDate is null) return "Choose the end date.";
        if (request.FromDate.Value.Date > request.ToDate.Value.Date) return "End date can't be earlier than start date.";

        var userId = NormalizeUserId(request.UserId);
        if (string.IsNullOrWhiteSpace(userId)) return "Choose a user.";
        if (!string.Equals(userId, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            var users = await _reports.GetUsersAsync();
            if (!users.Any(user => string.Equals(user.UserId, userId, StringComparison.OrdinalIgnoreCase)))
                return "Choose a user from the list.";
        }

        return null;
    }

    private static string NormalizeUserId(string? userId)
    {
        var value = userId?.Trim() ?? string.Empty;
        return string.Equals(value, "ALL", StringComparison.OrdinalIgnoreCase) ? "ALL" : value;
    }
}
