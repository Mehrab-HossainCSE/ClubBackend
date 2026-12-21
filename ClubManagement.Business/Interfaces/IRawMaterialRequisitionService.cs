using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;
namespace ClubManagement.Business.Interfaces;
public interface IRawMaterialRequisitionService
{
    Task<RawMaterialRequisitionData> GetAsync(string userId);
    Task<Result> AddLineAsync(string userId, AddRequisitionLineRequest request);
    Task<Result> RemoveLineAsync(string userId, int rawMaterialId);
    Task<Result<string>> PostAsync(string userId, PostRequisitionRequest request);
    Task<RequisitionApprovalData> GetApprovalsAsync(string? poNo);
    Task<Result> ApproveAsync(string userId, ApproveRequisitionRequest request);
}
