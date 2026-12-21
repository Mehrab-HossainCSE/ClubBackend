using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

/// <summary>Reports > Stock Report > Member Wise Consumption Report (R033).</summary>
public interface IMemberConsumptionReportService
{
    Task<List<MemberConsumptionReportMember>> GetMembersAsync();
    Task<Result<MemberConsumptionReport>> GetReportAsync(MemberConsumptionReportRequest request, string generatedBy);
}
