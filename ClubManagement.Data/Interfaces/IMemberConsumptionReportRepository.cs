using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>Reads for the Member Wise Consumption Report (R033). Reads only; nothing is written.</summary>
public interface IMemberConsumptionReportRepository
{
    Task<List<MemberConsumptionReportMember>> GetMasterMembersAsync();
    Task<MemberConsumptionReportMember?> GetMasterMemberAsync(string prvCusId);
    Task<List<RawMaterialConsumptionRow>> GetConsumptionAsync(DateTime fromDate, DateTime toDate, int groupId, int rawMaterialId, int kitchenId, string prvCusId);
    Task<List<NonInventorySaleRow>> GetNonInventorySalesAsync(DateTime fromDate, DateTime toDate, int kitchenId, string prvCusId);
}
