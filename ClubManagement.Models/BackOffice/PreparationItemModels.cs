namespace ClubManagement.Models.BackOffice;

public sealed class PreparationItemOperationData
{
    public List<PreparationItemOptionDto> Items { get; init; } = [];
    public List<PreparationItemRequisitionDto> Requisitions { get; init; } = [];
}
public sealed class PreparationItemOptionDto { public int Id { get; init; } public string Name { get; init; } = ""; public int UnitId { get; init; } public string UnitName { get; init; } = ""; }
public sealed class PreparationItemRequisitionDto { public int Code { get; init; } public string Name { get; init; } = ""; public string Unit { get; init; } = ""; public decimal ReqQty { get; init; } }
public sealed class PreparationItemRecipeLineDto { public int ElementCode { get; init; } public string ElementName { get; init; } = ""; public string UnitName { get; init; } = ""; public string ElementType { get; init; } = ""; public decimal RequiredQty { get; init; } public decimal BalanceQty { get; init; } public bool IsNonInventory { get; init; } }
public sealed class PreparationItemProductionPreview { public string ItemName { get; init; } = ""; public int UnitId { get; init; } public string UnitName { get; init; } = ""; public List<PreparationItemRecipeLineDto> Lines { get; init; } = []; }
public sealed class SavePreparationItemProductionRequest { public int ItemId { get; init; } public decimal BatchQty { get; init; } public DateTime ExpiryDate { get; init; } public string Remarks { get; init; } = ""; public int? RequisitionCode { get; init; } }
public sealed class PreparationItemProductionResultDto { public string BatchNo { get; init; } = ""; }
public sealed class PreparationItemDonationData { public List<PreparationItemProductionLotDto> Lots { get; init; } = []; }
public sealed class PreparationItemProductionLotDto { public decimal Id { get; init; } public string BatchNo { get; init; } = ""; public string ItemId { get; init; } = ""; public string ItemName { get; init; } = ""; public decimal ItemQty { get; init; } public int UnitId { get; init; } public string UnitName { get; init; } = ""; public DateTime ExpiryDate { get; init; } }
public sealed class PreparationItemDonationRequest { public string ItemId { get; init; } = ""; public decimal ItemQty { get; init; } public string Remarks { get; init; } = ""; }
public sealed class PreparationItemDonationBatchRequest { public string Remarks { get; init; } = ""; public List<PreparationItemDonationRequest> Donations { get; init; } = []; }
