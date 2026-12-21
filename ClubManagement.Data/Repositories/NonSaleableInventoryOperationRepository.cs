using System.Data;
using System.Globalization;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

public sealed class NonSaleableInventoryOperationRepository : INonSaleableInventoryOperationRepository
{
    private sealed class ItemRow
    {
        public int Id { get; init; }
        public string Name { get; init; } = "";
        public int CategoryId { get; init; }
        public string CategoryName { get; init; } = "";
        public decimal CostValue { get; init; }
    }
    private sealed class StockRow
    {
        public int Id { get; init; }
        public decimal BalanceQty { get; init; }
    }
    private readonly IDbConnectionFactory _factory;
    public NonSaleableInventoryOperationRepository(IDbConnectionFactory factory) => _factory = factory;

    public async Task<NonSaleableInventoryOperationData> GetDataAsync()
    {
        using var db = _factory.CreateConnection();
        var data = new NonSaleableInventoryOperationData();
        data.Categories.AddRange(await db.QueryAsync<SetupOptionDto>("SELECT Id,ISNULL(CategoryName,'') AS Name FROM dbo.NonSalebleInventoryCategory ORDER BY CategoryName"));
        data.Items.AddRange(await db.QueryAsync<NonSaleableInventoryItemDto>(@"SELECT ItemId AS Id,ISNULL(ItemName,'') AS Name,Category AS CategoryId,ISNULL(CategoryName,'') AS CategoryName,CostValue FROM dbo.NonSalebleInventory ORDER BY ItemName"));
        data.Stocks.AddRange(await db.QueryAsync<NonSaleableInventoryStockDto>(@"SELECT ItemId,ISNULL(ItemName,'') AS ItemName,Category AS CategoryId,ISNULL(CategoryName,'') AS CategoryName,CostValue,BalanceQty FROM dbo.NonSalebleInventoryStock ORDER BY ItemName"));
        return data;
    }

    public async Task<string?> PostAsync(string userId, NonSaleableInventoryOperationRequest request, bool damage)
    {
        using var db = _factory.CreateConnection(); db.Open(); using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var table = damage ? "NonSalebleInventoryDamage" : "NonSalebleInventoryPurchase";
            var qtyField = damage ? "DamageQty" : "PurchaseQty";
            var date = DateTime.Now; var prefix = $"{date:yyyy/MM}/"; var user = userId.Length > 50 ? userId[..50] : userId;
            var sequence = await db.ExecuteScalarAsync<int>($@"SELECT ISNULL(MAX(TRY_CONVERT(int,RIGHT(ChallanNo,4))),0)+1 FROM dbo.{table} WITH (UPDLOCK,HOLDLOCK) WHERE ChallanNo LIKE @Prefix+'%'", new { Prefix = prefix }, tx);
            var challan = prefix + sequence.ToString("0000", CultureInfo.InvariantCulture);
            foreach (var line in request.Lines)
            {
                var item = await db.QueryFirstOrDefaultAsync<ItemRow>(@"SELECT ItemId AS Id,ISNULL(ItemName,'') AS Name,Category AS CategoryId,ISNULL(CategoryName,'') AS CategoryName,CostValue FROM dbo.NonSalebleInventory WITH (HOLDLOCK) WHERE ItemId=@ItemId", new { line.ItemId }, tx);
                if (item is null) { tx.Rollback(); return null; }
                var parameters = new { item.CategoryId, item.CategoryName, line.ItemId, item.Name, line.Quantity, line.CostValue, ChallanNo = challan, Remarks = request.Remarks?.Trim() ?? "", CreateBy = user, CreateDate = date };
                var insertSql = $@"INSERT dbo.{table} (Category,CategoryName,ItemId,ItemName,{qtyField},CostValue,ChallanNo,Remarks,CreateBy,CreateDate)
VALUES (@CategoryId,@CategoryName,@ItemId,@Name,@Quantity,@CostValue,@ChallanNo,@Remarks,@CreateBy,@CreateDate)";
                await db.ExecuteAsync(insertSql, parameters, tx);
                var stock = await db.QueryFirstOrDefaultAsync<StockRow>("SELECT Id,BalanceQty FROM dbo.NonSalebleInventoryStock WITH (UPDLOCK,HOLDLOCK) WHERE ItemId=@ItemId", new { line.ItemId }, tx);
                if (stock is null)
                {
                    var balance = damage ? -line.Quantity : line.Quantity;
                    await db.ExecuteAsync(@"INSERT dbo.NonSalebleInventoryStock (Category,CategoryName,ItemId,ItemName,CostValue,CreateBy,CreateDate,BalanceQty)
VALUES (@CategoryId,@CategoryName,@ItemId,@Name,@CostValue,@CreateBy,@CreateDate,@BalanceQty)", new { item.CategoryId, item.CategoryName, line.ItemId, item.Name, line.CostValue, CreateBy = user, CreateDate = date, BalanceQty = balance }, tx);
                }
                else
                {
                    var nextBalance = damage ? stock.BalanceQty - line.Quantity : stock.BalanceQty + line.Quantity;
                    await db.ExecuteAsync("UPDATE dbo.NonSalebleInventoryStock SET BalanceQty=@BalanceQty,UpdateBy=@UpdateBy,UpdateDate=@UpdateDate WHERE Id=@Id", new { BalanceQty = nextBalance, UpdateBy = user, UpdateDate = date, stock.Id }, tx);
                }
            }
            tx.Commit(); return challan;
        }
        catch { tx.Rollback(); throw; }
    }

    public async Task<List<NonSaleableInventoryHistoryDto>> GetHistoryAsync(DateTime fromDate, DateTime toDate, bool damage)
    {
        using var db = _factory.CreateConnection();
        var table = damage ? "NonSalebleInventoryDamage" : "NonSalebleInventoryPurchase";
        var qtyField = damage ? "DamageQty" : "PurchaseQty";
        return (await db.QueryAsync<NonSaleableInventoryHistoryDto>($@"SELECT ChallanNo,MAX(CreateDate) AS CreateDate,COUNT(*) AS LineCount,SUM({qtyField}) AS TotalQty FROM dbo.{table}
WHERE CreateDate>=@FromDate AND CreateDate<DATEADD(day,1,@ToDate) GROUP BY ChallanNo ORDER BY MAX(CreateDate) DESC", new { FromDate = fromDate.Date, ToDate = toDate.Date })).ToList();
    }
}
