using System.Data;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.FrontOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

public class FrontOfficeTransactionFactory : IFrontOfficeTransactionFactory
{
    private readonly IDbConnectionFactory _connectionFactory;

    public FrontOfficeTransactionFactory(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public Task<IFrontOfficeTransaction> BeginAsync()
    {
        var connection = _connectionFactory.CreateConnection();
        connection.Open();
        IFrontOfficeTransaction tx = new FrontOfficeTransaction(connection, connection.BeginTransaction());
        return Task.FromResult(tx);
    }
}

/// <summary>
/// The writes of legacy SaleRepositories.Save and FrmVoidInvoice.btnVoid_Click, parameterized,
/// in the same statement order, inside one transaction.
/// </summary>
public sealed class FrontOfficeTransaction : IFrontOfficeTransaction
{
    private readonly IDbConnection _db;
    private readonly IDbTransaction _tx;
    private bool _committed;

    public FrontOfficeTransaction(IDbConnection db, IDbTransaction tx)
    {
        _db = db;
        _tx = tx;
    }

    public async Task AcquireLockAsync(string resource)
    {
        var p = new DynamicParameters();
        p.Add("@Resource", resource);
        p.Add("@LockMode", "Exclusive");
        p.Add("@LockOwner", "Transaction");
        p.Add("@LockTimeout", 30000);
        p.Add("@Result", dbType: DbType.Int32, direction: ParameterDirection.ReturnValue);
        await _db.ExecuteAsync("sp_getapplock", p, _tx, commandType: CommandType.StoredProcedure);
        if (p.Get<int>("@Result") < 0)
        {
            throw new InvalidOperationException("Another order is being saved. Please try again.");
        }
    }

    // ---------- reads ----------

    // TempSaleRepositories.GenerateOrderNo
    public async Task<(string? OrderNo, string? Type)> CreateOrderNoAsync(string userId, string prefix, string prvCusId)
    {
        var row = await _db.QueryFirstOrDefaultAsync("SP_CreateOrderNo", new { UserID = userId, Prefix = prefix, PrvCusId = prvCusId }, _tx, commandType: CommandType.StoredProcedure);
        if (row == null) return (null, null);
        var dict = (IDictionary<string, object?>)row;
        dict.TryGetValue("OrderNo", out var orderNo);
        dict.TryGetValue("TYPE", out var type);
        return (orderNo?.ToString(), type?.ToString());
    }

    // SaleRepositories.GenerateInvoiceNo
    public Task<string?> GetMaxSaleInvoiceAsync() =>
        _db.ExecuteScalarAsync<string?>("SELECT MAX(Invoice) Invoice FROM dbo.Sale WHERE LEFT(Invoice, 2) <> 'CR'", transaction: _tx);

    // SaleRepositories.GenerateVoidInvoiceNo
    public Task<string?> GetMaxVoidInvoiceAsync(string shopId) =>
        _db.ExecuteScalarAsync<string?>("SELECT MAX(Invoice) Invoice FROM dbo.SSummary WHERE LEFT(Invoice, 5) = @Prefix", new { Prefix = "CR" + shopId }, _tx);

    public async Task<decimal> GetBalanceAsync(string prvCusId) =>
        await _db.ExecuteScalarAsync<decimal?>("SP_CustomerCurrentBalance", new { PrvCustId = prvCusId }, _tx, commandType: CommandType.StoredProcedure) ?? 0m;

    // ItemRepositories.Find (no IsActive filter)
    public Task<ItemLookupRow?> FindItemAsync(string itemId) =>
        _db.QueryFirstOrDefaultAsync<ItemLookupRow?>("SELECT TOP 1 Item_id, Item_name, IsInventory, isPreProductionItem FROM Items WHERE Item_id = @Id", new { Id = itemId }, _tx);

    public Task<OptionLookupRow?> FindOptionAsync(string optionsId) =>
        _db.QueryFirstOrDefaultAsync<OptionLookupRow?>("SELECT TOP 1 OptionsID, OptionsName, IsInventory FROM Options WHERE OptionsID = @Id", new { Id = optionsId }, _tx);

    public Task<AddonLookupRow?> FindAddonAsync(string addonsId) =>
        _db.QueryFirstOrDefaultAsync<AddonLookupRow?>("SELECT TOP 1 AddonsID, AddonsName, IsInventory FROM AddonsSetup WHERE AddonsID = @Id", new { Id = addonsId }, _tx);

    // ItemRecipeRepository.baseSelctionQuery
    public async Task<List<RecipeRow>> GetItemRecipesAsync(string itemId)
    {
        const string sql = @"
SELECT StandardQty, RawMaterialID, RecipeQty, ISNULL(stock.CPU / ConversionRate, 0) ReceipeCPU, Department
FROM   ItemRecipe
INNER JOIN dbo.RawMeterial ON RawMeterial.ID = ItemRecipe.RawMaterialID
INNER JOIN dbo.Items ON Items.Item_id = ItemRecipe.ItemId
INNER JOIN dbo.UnitType ON UnitType.ID = ItemRecipe.UnitId
LEFT JOIN dbo.RawMaterialStock stock ON stock.RawMeterialId = RawMeterial.ID
WHERE  ItemId = @Id";
        return (await _db.QueryAsync<RecipeRow>(sql, new { Id = itemId }, _tx)).ToList();
    }

    // OptionsRecipeRepository.baseSelctionQuery (no ISNULL on the cost, as in the legacy)
    public async Task<List<RecipeRow>> GetOptionRecipesAsync(string optionsId)
    {
        const string sql = @"
SELECT StandardQty, RawMaterialID, RecipeQty, (RawMaterialStock.CPU / ConversionRate) ReceipeCPU, CAST(KitchenID AS nvarchar(30)) AS Department
FROM   OptionsRecipe
INNER JOIN dbo.RawMeterial ON RawMeterial.ID = OptionsRecipe.RawMaterialID
INNER JOIN dbo.Options ON Options.OptionsID = OptionsRecipe.OptionsID
INNER JOIN dbo.UnitType ON UnitType.ID = OptionsRecipe.UnitId
LEFT JOIN dbo.RawMaterialStock ON RawMaterialStock.RawMeterialId = RawMeterial.ID
WHERE  OptionsRecipe.OptionsID = @Id";
        return (await _db.QueryAsync<RecipeRow>(sql, new { Id = optionsId }, _tx)).ToList();
    }

    // AddonsRecipeRepositories.baseSelctionQuery
    public async Task<List<RecipeRow>> GetAddonRecipesAsync(string addonsId)
    {
        const string sql = @"
SELECT StandardQty, RawMaterialID, RecipeQty, ISNULL(stock.CPU / ConversionRate, 0) ReceipeCPU, CAST(KitchenID AS nvarchar(30)) AS Department
FROM   dbo.AddonsRecipe
INNER JOIN dbo.RawMeterial ON RawMeterial.ID = AddonsRecipe.RawMaterialID
INNER JOIN dbo.AddonsSetup ON AddonsSetup.AddonsID = AddonsRecipe.AddonsID
INNER JOIN dbo.UnitType ON UnitType.ID = AddonsRecipe.UnitId
LEFT JOIN dbo.RawMaterialStock stock ON stock.RawMeterialId = RawMeterial.ID
WHERE  AddonsRecipe.AddonsID = @Id";
        return (await _db.QueryAsync<RecipeRow>(sql, new { Id = addonsId }, _tx)).ToList();
    }

    // RawMeterialRepository.GetAllRawMatStocksByExpireDateKitchen
    public async Task<List<KitchenStockRow>> GetKitchenStockAsync(int rawMaterialId, string department)
    {
        var rows = await _db.QueryAsync<KitchenStockRow>("SP_GetRawMatStocksByExpireDateKitchen",
            new { RawMaterialId = rawMaterialId.ToString(), ExpireDate = "", shopId = department ?? "" }, _tx, commandType: CommandType.StoredProcedure);
        return rows.ToList();
    }

    public Task<string?> GetRawMaterialNameAsync(int rawMaterialId) =>
        _db.ExecuteScalarAsync<string?>("SELECT TOP 1 Name FROM RawMeterial WHERE ID = @Id", new { Id = rawMaterialId }, _tx);

    // PreparationItemProductionRepositories.SelectAll(itemId)
    public async Task<List<PrepProductionRow>> GetPrepProductionAsync(string itemId) =>
        (await _db.QueryAsync<PrepProductionRow>("SELECT ID, ItemQty FROM PreparationItemProduction WHERE ItemId = @Id ORDER BY ExpiryDate ASC", new { Id = itemId }, _tx)).ToList();

    public async Task<bool> IsRawMaterialExpireAsync() =>
        await _db.ExecuteScalarAsync<bool?>("SELECT TOP 1 IsRawMaterialExpire FROM SoftwareConfiguration", transaction: _tx) == true;

    // ---------- writes ----------

    public async Task WriteOrderAsync(OrderWritePlan plan)
    {
        var s = plan.Summary;

        // SSummary (the prevent_insert trigger checks ServiceChargeId against ServiceCharge)
        const string summarySql = @"
INSERT INTO dbo.SSummary
       (Invoice, OrderNo, SaleDT, TotalCost, TotalAmt, Discount, DiscAmt, VAT, ScAmt, ServiceCharge,
        NetAmt, PayType, Salesman, ShopID, CounterID, PrvCusID, ReturnedAmt,
        rTotalCost, cInvoice, ReturnedType, TblNo, Waiter, KOT, PaidAmt,
        TSEC, UserId, Transfer, WaiterID, Area, PrvBalance, NewBalance, ChairId, ServiceChargeId)
VALUES (@Invoice, @OrderNo, @SaleDT, @TotalCost, @TotalAmt, 0, 0, @VAT, @ScAmt, @ServiceCharge,
        @NetAmt, N'', N'', @ShopID, @CounterID, @PrvCusID, 0,
        @TotalCost, N'', N'', @TblNo, @Waiter, @KOT, @PaidAmt,
        N'', @UserId, N'', @WaiterID, @Area, @PrvBalance, @NewBalance, @ChairId, @ServiceChargeId)";
        await _db.ExecuteAsync(summarySql, s, _tx);

        const string kotSql = @"
INSERT INTO dbo.KOTProcessing (KOT, Waiter, WaiterId, UserId, KOTStatus, OrderType, StatusTime, OrderFrom, ServeDate)
VALUES (@KOT, @Waiter, @WaiterId, @UserId, 'NEW', 'Dine In', @Now, @OrderFrom, @Now)";
        await _db.ExecuteAsync(kotSql, new { s.KOT, s.Waiter, WaiterId = s.WaiterID, s.UserId, plan.Now, plan.OrderFrom }, _tx);

        const string saleSql = @"
INSERT INTO Sale
       (Invoice, OrderNo, SaleDT, SupID, CategoryId, Item_id, ItemSL, OptionsID, OptionsGroupName,
        AddonsID, ItemName, CPU, RPU, SQty, rQty, rAmt, cInvoice, ShopID, PayType,
        TotalCost, TotalAmt, Discount, DiscAmt, DiscAmtPrd, Sc, ScAmt, VAT, NetAmt,
        PaidAmt, Salesman, CounterID, PrvCusID, VATPrcnt, DiscPrcnt, Returned, TblNo,
        Persons, Waiter, KOT, UserId, ServiceCharge, IsHappyHourPrice, IsPrinted, Instruction, IsInvoicePrint, Area,
        PrvBalance, NewBalance, InstructionIDs, Priority, ContinentalRPU, Department)
VALUES (@Invoice, @OrderNo, @SaleDT, N'', (SELECT COALESCE((SELECT Item_CategoryId FROM dbo.Items WHERE Item_id = @ItemId), 'C9999')), @ItemId, @ItemSL, @OptionsID, @OptionsGroupName,
        @AddonsID, @ItemName, @CPU, @RPU, @SQty, 0, 0, N'', @ShopID, N'',
        @TotalCost, @TotalAmt, 0, 0,
        (CASE WHEN @OptionsID = '' THEN
                  (CASE WHEN @IsHappyHourPrice = 'Y' THEN (SELECT Item_RegularPrice - Item_HHPrice FROM Items WHERE Items.Item_id = @ItemId) ELSE 0 END)
              WHEN @OptionsID <> '' THEN
                  (CASE WHEN @IsHappyHourPrice = 'Y' THEN (SELECT RegularPrice - HHPrice FROM Options WHERE Options.OptionsID = @OptionsID) ELSE 0 END)
              ELSE 0 END),
        @Sc, @ScAmt, @VAT, @NetAmt,
        0, N'', @CounterID, @PrvCusID, @VATPrcnt, 0, N'', @TblNo,
        0, @Waiter, @KOT, @UserId, @ServiceCharge, @IsHappyHourPrice, 'N', @Instruction, @IsInvoicePrint, @Area,
        @PrvBalance, @NewBalance, @InstructionIDs, @Priority, @ContinentalRPU, @Department)";
        foreach (var line in plan.Lines)
        {
            await _db.ExecuteAsync(saleSql, line, _tx);
        }

        foreach (var p in plan.PrepUpdates)
        {
            if (p.Take.HasValue)
                await _db.ExecuteAsync("UPDATE [dbo].[PreparationItemProduction] SET [ItemQty] = [ItemQty] - @Take WHERE [ID] = @Id", new { p.Take, p.Id }, _tx);
            else
                await _db.ExecuteAsync("UPDATE [dbo].[PreparationItemProduction] SET [ItemQty] = 0 WHERE [ID] = @Id", new { p.Id }, _tx);
        }

        const string stockSql = @"
UPDATE dbo.RawMaterialStockKitchen SET BAL_QTY = BAL_QTY - @Qty, SalesQty = SalesQty + @Qty
WHERE  RawMeterialId = @RawMaterialId AND ExpireDate = @ExpireDate AND ShopId = @ShopId";
        foreach (var u in plan.StockUpdates)
        {
            await _db.ExecuteAsync(stockSql, new { u.Qty, u.RawMaterialId, ExpireDate = u.ExpireDate.Date, u.ShopId }, _tx);
        }

        const string rawSql = @"
INSERT INTO [SaleRawMaterial] ([Invoice], [SaleDT], [RawMaterialId], [RawMaterialSQty], [RawMaterialRQty], [RawMaterialCPU], Item_id, OptionsID, AddonsID, Department, ExpireDate)
VALUES (@Invoice, @SaleDT, @RawMaterialId, @RawMaterialSQty, 0, @RawMaterialCPU, @ItemId, @OptionsID, @AddonsID, @Department, @ExpireDate)";
        foreach (var r in plan.RawMaterials)
        {
            await _db.ExecuteAsync(rawSql, new
            {
                r.Invoice, r.SaleDT, r.RawMaterialId, RawMaterialSQty = Math.Abs(r.RawMaterialSQty), r.RawMaterialCPU,
                r.ItemId, r.OptionsID, r.AddonsID, r.Department, r.ExpireDate
            }, _tx);
        }

        // Posted to the master member of the card holder's membership.
        const string ledgerSql = @"
INSERT INTO dbo.CustomerLedger (PrvCusID, Amount, Description, Dates, UpdateBy, UpdateDate, TransactionType, TransactionFrom)
VALUES ((SELECT PrvCusID FROM Customer
         WHERE  MembershipNO = (SELECT MembershipNO FROM Customer WHERE PrvCusID = @PrvCusID AND (@Today < ISNULL(ExpireDate, @Tomorrow)))
           AND  Customer.IsMasterMember = 1 AND (@Today < ISNULL(ExpireDate, @Tomorrow))),
        -@Amount, @Invoice, @Today, @UserId, @Today, 'Sale', @OrderFrom)";
        await _db.ExecuteAsync(ledgerSql, new
        {
            s.PrvCusID, Amount = s.NetAmt, s.Invoice, s.UserId, plan.OrderFrom,
            Today = plan.Now.Date, Tomorrow = plan.Now.Date.AddDays(1)
        }, _tx);
    }

    // FrmVoidInvoice.btnVoid_Click
    public async Task WriteVoidAsync(string invoice, string creditInvoice, List<VoidLineWrite> lines, string counterId, string userId, string reason)
    {
        await _db.ExecuteAsync("DELETE FROM TempSalesVoid WHERE Invoice = @Invoice", new { Invoice = invoice }, _tx);

        const string sql = @"
INSERT INTO TempSalesVoid (CounterId, UserId, PrvCusID, Item_id, ItemSL, OptionsID, AddonsID, Invoice, VQty)
VALUES (@CounterId, @UserId, @PrvCusID, @ItemId, @ItemSL, @OptionsID, @AddonsID, @Invoice, @VQty)";
        foreach (var line in lines)
        {
            await _db.ExecuteAsync(sql, line, _tx);
        }

        await _db.ExecuteAsync("SP_VoidInvoice",
            new { crInvoice = invoice, Invoice = creditInvoice, CounterId = counterId, UserId = userId, Description = reason },
            _tx, commandType: CommandType.StoredProcedure);

        await _db.ExecuteAsync("sp_voidItemRawMaterialAdjust", new { invoice, cinvoice = creditInvoice }, _tx, commandType: CommandType.StoredProcedure);
    }

    public void Commit()
    {
        _tx.Commit();
        _committed = true;
    }

    public void Dispose()
    {
        if (!_committed)
        {
            try { if (_tx.Connection != null) _tx.Rollback(); } catch { /* already rolled back by the server */ }
        }
        _tx.Dispose();
        _db.Dispose();
    }
}
