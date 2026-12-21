using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

public interface ITopupReportService
{
    Task<List<TopupReportUserDto>> GetUsersAsync();
    Task<Result<ReportResponse<TopupReportDetailRow>>> GetDetailsAsync(TopupReportRequest request, string generatedBy);
    Task<Result<ReportResponse<RefundReportRow>>> GetRefundsAsync(TopupReportRequest request, string generatedBy);
    Task<Result<ReportResponse<TopupReportSummaryRow>>> GetSummaryAsync(TopupReportRequest request, string generatedBy);
    Task<Result<ReportResponse<TopupCashCardRow>>> GetCashCardAsync(TopupReportRequest request, string generatedBy);
}
