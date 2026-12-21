using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

public interface IKitchenIssueReportService
{
    Task<Result<List<string>>> GetChallansAsync(KitchenIssueChallansRequest request);
    Task<Result<SalesReportPage>> GetAsync(KitchenIssueReportRequest request, string generatedBy);
}
