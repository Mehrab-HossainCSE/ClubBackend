namespace ClubManagement.Models.BackOffice;

public sealed class RawMaterialPurchaseOrderData
{
    public string LoadedRequisitionNo { get; set; } = "";
    public List<PurchaseOrderSupplierDto> Suppliers { get; init; } = [];
    public List<PurchaseOrderGroupDto> Groups { get; init; } = [];
    public List<PurchaseOrderMaterialDto> Materials { get; init; } = [];
    public List<PurchaseOrderRequisitionDto> Requisitions { get; init; } = [];
    public List<PurchaseOrderLineDto> Lines { get; init; } = [];
}
public sealed class PurchaseOrderSupplierDto { public int Id { get; init; } public string Name { get; init; } = ""; }
public sealed class PurchaseOrderGroupDto { public int Id { get; init; } public string Name { get; init; } = ""; }
public sealed class PurchaseOrderMaterialDto { public int Id { get; init; } public int GroupId { get; init; } public string Name { get; init; } = ""; public int UnitId { get; init; } public string UnitName { get; init; } = ""; public decimal Cpu { get; init; } }
public sealed class PurchaseOrderRequisitionDto { public string PoNo { get; init; } = ""; public int SupplierId { get; init; } }
public sealed class PurchaseOrderLineDto { public int RawMaterialId { get; init; } public string RawMaterialName { get; init; } = ""; public int UnitId { get; init; } public string UnitName { get; init; } = ""; public decimal AppCost { get; init; } public decimal OrderQty { get; init; } public string SupplierId { get; init; } = ""; public decimal OrderApprovedQty { get; init; } }
public sealed class PurchaseOrderAddLineRequest { public int SupplierId { get; init; } public int RawMaterialId { get; init; } public decimal AppCost { get; init; } public decimal OrderQty { get; init; } }
public sealed class PostPurchaseOrderRequest { public int SupplierId { get; init; } public DateTime PoDate { get; init; } public DateTime DeliveryDate { get; init; } public string Remarks { get; init; } = ""; public string RequisitionNo { get; init; } = ""; }
public sealed class LoadApprovedRequisitionRequest { public int SupplierId { get; init; } public string RequisitionNo { get; init; } = ""; }
