using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

public interface ITopupReportRepository
{
    Task<List<TopupReportUserDto>> GetUsersAsync();
    Task<List<TopupReportDetailRow>> GetDetailsAsync(DateTime fromDate, DateTime toDate, string userId);
    Task<List<RefundReportRow>> GetRefundsAsync(DateTime fromDate, DateTime toDate, string userId);
    Task<List<TopupCashCardRow>> GetCashCardAsync(DateTime fromDate, DateTime toDate, string userId);
}
