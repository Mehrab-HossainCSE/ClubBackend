using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;
namespace ClubManagement.Business.Services;
public sealed class RawMaterialRequisitionService : IRawMaterialRequisitionService
{
    private readonly IRawMaterialRequisitionRepository _repository;
    public RawMaterialRequisitionService(IRawMaterialRequisitionRepository repository) => _repository = repository;
    public Task<RawMaterialRequisitionData> GetAsync(string userId) => _repository.GetAsync(userId);
    public async Task<Result> AddLineAsync(string userId, AddRequisitionLineRequest request)
    {
        if (request.SupplierId <= 0) return Result.Fail("Select supplier");
        if (request.RawMaterialId <= 0) return Result.Fail("Select Raw material");
        if (request.AppCost <= 0 || request.OrderQty <= 0) return Result.Fail("Enter valid price and quantity.");
        if (request.AppCost > 10_000_000 || request.OrderQty > 10_000_000 || decimal.Round(request.AppCost, 4) != request.AppCost || decimal.Round(request.OrderQty, 4) != request.OrderQty) return Result.Fail("Price and quantity must be within range and have at most 4 decimal places.");
        return await _repository.AddLineAsync(userId, request) ? Result.Success("Added") : Result.Fail("Could not add requisition line.");
    }
    public async Task<Result> RemoveLineAsync(string userId, int rawMaterialId) => await _repository.RemoveLineAsync(userId, rawMaterialId) ? Result.Success("Removed") : Result.Fail("Requisition line was not found.");
    public async Task<Result<string>> PostAsync(string userId, PostRequisitionRequest request)
    {
        if (request.SupplierId <= 0) return Result<string>.Fail("Select supplier");
        if (request.PoDate.Date > DateTime.Today || request.DeliveryDate.Date < request.PoDate.Date) return Result<string>.Fail("Enter valid requisition and delivery dates.");
        var poNo = await _repository.PostAsync(userId, request);
        return poNo is null ? Result<string>.Fail("Add at least one raw material before posting.") : SetupRules.Saved(poNo, "Requisition Posted Successfully");
    }
    public Task<RequisitionApprovalData> GetApprovalsAsync(string? poNo) => _repository.GetApprovalsAsync(poNo);
    public async Task<Result> ApproveAsync(string userId, ApproveRequisitionRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.PoNo) || request.Lines.Count == 0) return Result.Fail("Select a requisition and review its lines.");
        if (request.Lines.Any(x => x.ApprovedQty < 0 || x.AppCost < 0 || x.ApprovedQty > 10_000_000 || x.AppCost > 10_000_000 || decimal.Round(x.ApprovedQty, 4) != x.ApprovedQty || decimal.Round(x.AppCost, 4) != x.AppCost)) return Result.Fail("Enter valid approved quantities and prices.");
        return await _repository.ApproveAsync(userId, request) ? Result.Success("Requisition Approved Successfully") : Result.Fail("This requisition is no longer pending. Refresh and try again.");
    }
}
