namespace ClubManagement.Models.BackOffice;

public sealed class StockReconciliationData
{
    public List<SetupOptionDto> Locations { get; init; } = [];
    public List<SetupOptionDto> Groups { get; init; } = [];
    public List<SetupOptionDto> Materials { get; init; } = [];
}

public sealed class StockReconciliationLotDto
{
    public int RawMaterialId { get; init; }
    public string RawMaterialName { get; init; } = "";
    public int GroupId { get; init; }
    public string GroupName { get; init; } = "";
    public string UnitName { get; init; } = "";
    public DateTime ExpireDate { get; init; }
    public decimal Cpu { get; init; }
    public decimal RecipeCpu { get; init; }
    public decimal StockQty { get; init; }
    public decimal? PhysicalQty { get; set; }
    public decimal ImbalanceQty => (PhysicalQty ?? StockQty) - StockQty;
}

public sealed class SaveStockReconciliationRequest
{
    public int ShopId { get; init; }
    public string AuthorizationPassword { get; init; } = "";
    public List<StockReconciliationLineRequest> Lines { get; init; } = [];
}

public sealed class StockReconciliationLineRequest
{
    public int RawMaterialId { get; init; }
    public DateTime ExpireDate { get; init; }
    public decimal StockQty { get; init; }
    public decimal PhysicalQty { get; init; }
}

public sealed class StockReconciliationHistoryDto
{
    public string StockReconciliationNo { get; init; } = "";
    public DateTime CreateDate { get; init; }
    public string LocationName { get; init; } = "";
    public int LineCount { get; init; }
}

public sealed class StockReconciliationResultDto { public string StockReconciliationNo { get; init; } = ""; }
