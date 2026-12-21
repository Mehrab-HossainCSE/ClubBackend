namespace ClubManagement.Models.BackOffice;

public sealed class NonSaleableInventoryOperationData
{
    public List<SetupOptionDto> Categories { get; init; } = [];
    public List<NonSaleableInventoryItemDto> Items { get; init; } = [];
    public List<NonSaleableInventoryStockDto> Stocks { get; init; } = [];
}

public sealed class NonSaleableInventoryItemDto
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public int CategoryId { get; init; }
    public string CategoryName { get; init; } = "";
    public decimal CostValue { get; init; }
}

public sealed class NonSaleableInventoryStockDto
{
    public int ItemId { get; init; }
    public string ItemName { get; init; } = "";
    public int CategoryId { get; init; }
    public string CategoryName { get; init; } = "";
    public decimal CostValue { get; init; }
    public decimal BalanceQty { get; init; }
}

public sealed class NonSaleableInventoryOperationLineRequest
{
    public int ItemId { get; init; }
    public decimal Quantity { get; init; }
    public decimal CostValue { get; init; }
}

public sealed class NonSaleableInventoryOperationRequest
{
    public string Remarks { get; init; } = "";
    public List<NonSaleableInventoryOperationLineRequest> Lines { get; init; } = [];
}

public sealed class NonSaleableInventoryOperationResultDto { public string ChallanNo { get; init; } = ""; }

public sealed class NonSaleableInventoryHistoryDto
{
    public string ChallanNo { get; init; } = "";
    public DateTime CreateDate { get; init; }
    public int LineCount { get; init; }
    public decimal TotalQty { get; init; }
}
