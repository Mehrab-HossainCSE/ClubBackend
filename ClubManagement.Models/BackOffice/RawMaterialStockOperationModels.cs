namespace ClubManagement.Models.BackOffice;

public sealed class ReceivingData
{
    public bool TracksExpiry { get; init; }
    public List<PurchaseOrderSupplierDto> Suppliers { get; init; } = [];
    public List<UnreceivedPurchaseOrderDto> PurchaseOrders { get; init; } = [];
}
public sealed class UnreceivedPurchaseOrderDto { public string PoNo { get; init; } = ""; public int SupplierId { get; init; } public string SupplierName { get; init; } = ""; public DateTime DeliveryDate { get; init; } }
public sealed class UnreceivedPurchaseOrderLineDto { public int RawMaterialId { get; init; } public string RawMaterialName { get; init; } = ""; public int UnitId { get; init; } public string UnitName { get; init; } = ""; public decimal AppCost { get; init; } public decimal OrderQty { get; init; } public decimal RcvQty { get; init; } public decimal ConversionRate { get; init; } }
public sealed class ReceivePurchaseOrderRequest { public string PoNo { get; init; } = ""; public string ChallanReference { get; init; } = ""; public string Remarks { get; init; } = ""; public List<ReceivePurchaseOrderLineRequest> Lines { get; init; } = []; }
public sealed class ReceivePurchaseOrderLineRequest { public int RawMaterialId { get; init; } public decimal Qty { get; init; } public decimal BonusQty { get; init; } public decimal Cpu { get; init; } public DateTime? ExpireDate { get; init; } }
public sealed class AvailableStockLotDto { public int RawMaterialId { get; init; } public string RawMaterialName { get; init; } = ""; public int UnitId { get; init; } public string UnitName { get; init; } = ""; public DateTime ExpireDate { get; init; } public decimal Cpu { get; init; } public decimal BalanceQty { get; init; } }
public sealed class StockOperationData { public List<PurchaseOrderSupplierDto> Suppliers { get; init; } = []; public List<AvailableStockLotDto> Lots { get; init; } = []; }
public sealed class StockOperationRequest { public int SupplierId { get; init; } public DateTime OperationDate { get; init; } public string Remarks { get; init; } = ""; public List<StockOperationLineRequest> Lines { get; init; } = []; }
public sealed class StockOperationLineRequest { public int RawMaterialId { get; init; } public DateTime ExpireDate { get; init; } public decimal Qty { get; init; } }
public sealed class ChallanReturnData { public List<PurchaseOrderSupplierDto> Suppliers { get; init; } = []; public List<ReceivingChallanDto> Challans { get; init; } = []; }
public sealed class ReceivingChallanDto { public string ChallanNo { get; init; } = ""; public int SupplierId { get; init; } public string SupplierName { get; init; } = ""; public DateTime PostedDate { get; init; } }
public sealed class PostChallanReturnRequest { public string ChallanNo { get; init; } = ""; public string Remarks { get; init; } = ""; }

public sealed class KitchenOperationData
{
    public List<KitchenLookupDto> Kitchens { get; init; } = [];
    public List<RawMaterialLookupDto> RawMaterials { get; init; } = [];
}
public sealed class KitchenLookupDto { public int Id { get; init; } public string Name { get; init; } = ""; }
public sealed class RawMaterialLookupDto { public int Id { get; init; } public string Name { get; init; } = ""; public int UnitId { get; init; } public string UnitName { get; init; } = ""; public decimal ConversionRate { get; init; } public decimal Cpu { get; init; } public decimal BalanceQty { get; init; } }
public sealed class KitchenIssueLineRequest { public int RawMaterialId { get; init; } public decimal Qty { get; init; } }
public sealed class PostKitchenIssueRequest { public int KitchenId { get; init; } public DateTime IssueDate { get; init; } public string Remarks { get; init; } = ""; public List<KitchenIssueLineRequest> Lines { get; init; } = []; }
public sealed class PendingKitchenIssueDto { public string ChallanNo { get; init; } = ""; public string Ref { get; init; } = ""; public int KitchenId { get; init; } public string KitchenName { get; init; } = ""; public DateTime IssueDate { get; init; } }
public sealed class PendingKitchenIssueLineDto { public int Id { get; init; } public int RawMaterialId { get; init; } public string RawMaterialName { get; init; } = ""; public int UnitId { get; init; } public string UnitName { get; init; } = ""; public decimal Cpu { get; init; } public DateTime ExpireDate { get; init; } public decimal IssueQty { get; init; } public decimal ReceivedQty { get; init; } }
public sealed class ReceiveKitchenChallanRequest { public string ChallanNo { get; init; } = ""; public DateTime ReceivedDate { get; init; } public string Remarks { get; init; } = ""; public List<PendingKitchenIssueLineDto> Lines { get; init; } = []; }
public sealed class KitchenReturnLineRequest { public int RawMaterialId { get; init; } public decimal Qty { get; init; } }
public sealed class PostKitchenReturnRequest { public int KitchenId { get; init; } public DateTime ReturnDate { get; init; } public string Remarks { get; init; } = ""; public List<KitchenReturnLineRequest> Lines { get; init; } = []; }
