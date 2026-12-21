namespace ClubManagement.Models.BackOffice;

public sealed class RawMaterialRequisitionData
{
    public List<PurchaseOrderSupplierDto> Suppliers { get; init; } = [];
    public List<PurchaseOrderGroupDto> Groups { get; init; } = [];
    public List<PurchaseOrderMaterialDto> Materials { get; init; } = [];
    public List<RequisitionLineDto> Lines { get; init; } = [];
}
public sealed class RequisitionLineDto
{
    public int RawMaterialId { get; init; } public string RawMaterialName { get; init; } = ""; public int UnitId { get; init; }
    public string UnitName { get; init; } = ""; public decimal AppCost { get; init; } public decimal OrderQty { get; init; } public string SupplierId { get; init; } = "";
}
public sealed class AddRequisitionLineRequest { public int SupplierId { get; init; } public int RawMaterialId { get; init; } public decimal AppCost { get; init; } public decimal OrderQty { get; init; } }
public sealed class PostRequisitionRequest { public int SupplierId { get; init; } public DateTime PoDate { get; init; } public DateTime DeliveryDate { get; init; } public string Remarks { get; init; } = ""; }
public sealed class RequisitionSummaryDto { public string PoNo { get; init; } = ""; public DateTime PoDate { get; init; } public string SupplierName { get; init; } = ""; public decimal TotalQty { get; init; } public decimal TotalValue { get; init; } }
public sealed class RequisitionDetailDto { public int RawMaterialId { get; init; } public string RawMaterialName { get; init; } = ""; public int UnitId { get; init; } public string UnitName { get; init; } = ""; public decimal AppCost { get; init; } public decimal OrderQty { get; init; } public decimal OrderApprovedQty { get; init; } }
public sealed class ApproveRequisitionRequest { public string PoNo { get; init; } = ""; public string Remarks { get; init; } = ""; public List<ApproveRequisitionLineRequest> Lines { get; init; } = []; }
public sealed class ApproveRequisitionLineRequest { public int RawMaterialId { get; init; } public decimal AppCost { get; init; } public decimal ApprovedQty { get; init; } }
public sealed class RequisitionApprovalData { public List<RequisitionSummaryDto> Requisitions { get; init; } = []; public List<RequisitionDetailDto> Details { get; init; } = []; }
