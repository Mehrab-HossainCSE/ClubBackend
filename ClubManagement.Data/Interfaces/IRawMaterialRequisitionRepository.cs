using ClubManagement.Models.BackOffice;
namespace ClubManagement.Data.Interfaces;
public interface IRawMaterialRequisitionRepository
{
    Task<RawMaterialRequisitionData> GetAsync(string userId);
    Task<bool> AddLineAsync(string userId, AddRequisitionLineRequest request);
    Task<bool> RemoveLineAsync(string userId, int rawMaterialId);
    Task<string?> PostAsync(string userId, PostRequisitionRequest request);
    Task<RequisitionApprovalData> GetApprovalsAsync(string? poNo);
    Task<bool> ApproveAsync(string userId, ApproveRequisitionRequest request);
}
