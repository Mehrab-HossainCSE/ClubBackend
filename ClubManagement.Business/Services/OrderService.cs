using ClubManagement.Business.FrontOffice;
using ClubManagement.Business.Helpers;
using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.FrontOffice;
using ClubManagement.Models.Responses;
using Microsoft.Extensions.Logging;

namespace ClubManagement.Business.Services;

/// <summary>
/// Send KOT. Validation follows SalesNewMenuUI.SubmitMemberRequest; the save is SaleRepositories.Save for one
/// member, run in one transaction. The order lives in the browser, so nothing is written to TempSales.
/// </summary>
public class OrderService : IOrderService
{
    private const string InvoiceLock = "ClubManagement.FrontOffice.Invoice";

    private readonly IFrontOfficeRepository _repo;
    private readonly IFrontOfficeTransactionFactory _transactions;
    private readonly TimeProvider _clock;
    private readonly ILogger<OrderService> _logger;

    public OrderService(IFrontOfficeRepository repo, IFrontOfficeTransactionFactory transactions, TimeProvider clock, ILogger<OrderService> logger)
    {
        _repo = repo;
        _transactions = transactions;
        _clock = clock;
        _logger = logger;
    }

    private DateTime Now => _clock.GetLocalNow().DateTime;

    private sealed class Checked
    {
        public required MemberRow Member { get; init; }
        public required AreaDto Area { get; init; }
        public required ServiceTypeDto ServiceType { get; init; }
        public required TableRow Table { get; init; }
        public required List<OrderRow> Rows { get; init; }
        public required ScreenTotals Totals { get; init; }
    }

    // ---------- validation ----------

    public async Task<Result<ValidateOrderResponse>> ValidateAsync(OrderRequest request)
    {
        var (check, error, needsAttendance) = await CheckAsync(request, Now);
        if (check == null)
        {
            if (needsAttendance)
            {
                return Result<ValidateOrderResponse>.Success(new ValidateOrderResponse
                {
                    CanSubmit = false,
                    NeedsAttendance = true,
                    Message = "Member is not attend. Do you want to Make the member Attend?"
                });
            }
            return Result<ValidateOrderResponse>.Fail(error);
        }
        return Result<ValidateOrderResponse>.Success(new ValidateOrderResponse { CanSubmit = true });
    }

    /// <summary>The checks of SubmitMemberRequest, in its order, plus the server-side checks of the request itself.</summary>
    private async Task<(Checked? Check, string Error, bool NeedsAttendance)> CheckAsync(OrderRequest request, DateTime now)
    {
        // The reads do not depend on each other, so they run together; the checks below still run in the legacy order.
        var dayTask = CheckDayCloseAsync(now);
        var memberTask = string.IsNullOrWhiteSpace(request.PrvCusID) ? Task.FromResult<MemberRow?>(null) : _repo.GetActiveMemberAsync(request.PrvCusID);
        var areasTask = _repo.GetAreasAsync();
        var serviceTypesTask = _repo.GetServiceTypesAsync();
        var tablesTask = _repo.GetTablesAsync(request.AreaId);
        var chairsTask = _repo.GetChairsAsync(request.TableId);
        var menuTask = MenuSnapshot.LoadAsync(_repo);
        // The reads of the last checks start now as well, so the slow attendance read overlaps the others.
        // The member is read by this same PrvCusID, so today's sale is the same sum the member row would give.
        var attendanceTask = HasAttendanceAsync(memberTask, now);
        var todaysSaleTask = string.IsNullOrWhiteSpace(request.PrvCusID) ? Task.FromResult(0m) : _repo.GetTodaysSaleAsync(request.PrvCusID);
        var globalScTask = _repo.GetGlobalServiceChargePercentAsync();
        await Task.WhenAll(dayTask, memberTask, areasTask, serviceTypesTask, tablesTask, chairsTask, menuTask);

        // R1
        var dayError = await dayTask;
        if (dayError != null) return (null, dayError, false);

        var member = await memberTask;
        if (member == null) return (null, "Select a Member", false);
        if (request.Lines.Count == 0) return (null, "No Item added", false);

        var area = (await areasTask).FirstOrDefault(a => a.AreaId == request.AreaId);
        if (area == null) return (null, "Select an Area", false);
        var serviceType = (await serviceTypesTask).FirstOrDefault(s => s.Id == request.ServiceChargeId);
        if (serviceType == null) return (null, "Select a service type.", false);
        var table = (await tablesTask).FirstOrDefault(t => t.TableID == request.TableId);
        if (table == null) return (null, "Select a Table", false);

        if (request.ChairIds.Count == 0) return (null, "No Chair Selected", false);
        var chairs = await chairsTask;
        foreach (var chairId in request.ChairIds.Distinct())
        {
            var chair = chairs.FirstOrDefault(c => c.ChairId == chairId);
            if (chair == null) return (null, "No Chair Selected", false);
            // Booked chairs can't be picked on the desktop (they must be released first).
            if (chair.IsBooked) return (null, $"Chair {chair.ChairName} is booked. Release it before taking a new order.", false);
        }

        var menu = await menuTask;
        var (rows, buildError) = OrderRowBuilder.Build(request, menu, serviceType.ServiceChargePercent, now);
        if (rows == null) return (null, buildError, false);

        await Task.WhenAll(attendanceTask, todaysSaleTask, globalScTask);

        if (!await attendanceTask) return (null, string.Empty, true);

        // R12 with the on-screen net amount (D4, D6 reproduced)
        var totals = FrontOfficeRules.CalculateScreenTotals(rows, serviceType.ServiceChargePercent);
        var todaysSale = await todaysSaleTask;
        var globalSc = await globalScTask;
        if (FrontOfficeRules.IsDailyLimitOver(member.CreditLimit ?? 0, todaysSale, totals.NetAmount, globalSc))
        {
            return (null, "Daily Limit is over", false);
        }

        return (new Checked { Member = member, Area = area, ServiceType = serviceType, Table = table, Rows = rows, Totals = totals }, string.Empty, false);
    }

    private async Task<bool> HasAttendanceAsync(Task<MemberRow?> memberTask, DateTime now)
    {
        var member = await memberTask;
        return member != null && await _repo.HasAttendanceAsync(member.CardNo, now);
    }

    // DayCloseRepositroy.IsSalePossible
    private async Task<string?> CheckDayCloseAsync(DateTime now)
    {
        var businessDate = FrontOfficeRules.BusinessDate(now).Date;
        var previousTask = _repo.DayCloseExistsAsync(businessDate.AddDays(-1));
        var todayTask = _repo.DayCloseExistsAsync(businessDate);
        await Task.WhenAll(previousTask, todayTask);
        if (!await previousTask) return "Close Previous day before sale";
        if (await todayTask) return "Day already closed";
        return null;
    }

    // ---------- submit ----------

    public async Task<Result<SubmitOrderResponse>> SubmitAsync(SubmitOrderRequest request, string userId)
    {
        var now = Now;
        // The waiter does not depend on the order: read it while the order is checked.
        var waiterTask = FindWaiterAsync(userId);
        var (check, error, needsAttendance) = await CheckAsync(request, now);
        if (check == null)
        {
            return Result<SubmitOrderResponse>.Fail(needsAttendance ? "Member is not attend." : error);
        }

        // Independent reads, started together; checked below in the legacy order.
        var pinTask = _repo.IsPinValidAsync(check.Member.CardNo, LegacyPasswordHasher.Hash(request.Pin));
        var dayTask = CheckDayCloseAsync(now);
        await Task.WhenAll(pinTask, dayTask, waiterTask);

        // frmPasswordVerification
        if (!await pinTask)
        {
            return Result<SubmitOrderResponse>.Fail("Invalid PIN");
        }

        // OrderSubmitSequence checks the day again before saving
        var dayError = await dayTask;
        if (dayError != null) return Result<SubmitOrderResponse>.Fail(dayError);

        var waiter = await waiterTask;
        if (waiter == null) return Result<SubmitOrderResponse>.Fail("User casting as Waiter is failed");

        string invoice, orderNo;
        decimal netAmount;
        try
        {
            using var tx = await _transactions.BeginAsync();
            await tx.AcquireLockAsync(InvoiceLock);

            var (plan, planError) = await BuildPlanAsync(tx, check, request, userId, waiter, now);
            if (plan == null) return Result<SubmitOrderResponse>.Fail(planError);

            await tx.WriteOrderAsync(plan);
            tx.Commit();

            invoice = plan.Summary.Invoice;
            orderNo = plan.Summary.OrderNo;
            netAmount = plan.Summary.NetAmt;
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
        {
            // The legacy shows the database message (e.g. the SSummary prevent_insert trigger).
            _logger.LogWarning(ex, "Order save failed for member {PrvCusID}", request.PrvCusID);
            return Result<SubmitOrderResponse>.Fail(ex.Message);
        }

        // R18: after the save, outside the transaction, unless the area is Beverage
        if (!string.Equals(check.Area.AreaName.Trim(), FrontOfficeRules.BeverageAreaName, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                await _repo.BookChairsAsync(check.Area.AreaId, check.Table.TableID, request.ChairIds.Distinct(), check.Member.CardNo, Now);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Chair booking failed after invoice {Invoice}", invoice);
            }
        }

        return Result<SubmitOrderResponse>.Success(new SubmitOrderResponse { Invoice = invoice, OrderNo = orderNo, NetAmount = netAmount });
    }

    // SaleRepositories.Save: waiter = active WaiterSetup row of the user, else the default waiter 9999
    private async Task<WaiterRow?> FindWaiterAsync(string userId) =>
        await _repo.FindActiveWaiterByLoginAsync(userId) ?? await _repo.FindWaiterByIdAsync(FrontOfficeRules.DefaultWaiterId);

    /// <summary>SaleRepositories.Save: every read and calculation, before any write.</summary>
    private static async Task<(OrderWritePlan? Plan, string Error)> BuildPlanAsync(
        IFrontOfficeTransaction tx, Checked check, SubmitOrderRequest request, string userId, WaiterRow waiter, DateTime now)
    {
        var member = check.Member;
        var saleDt = FrontOfficeRules.BusinessDate(now);
        var isInvoicePrint = request.PrintInvoice ? "N" : "Y";

        // R15 order number
        var prefix = FrontOfficeRules.ShopId + now.ToString("yyyyMMdd");
        var (lastOrderNo, type) = await tx.CreateOrderNoAsync(userId, prefix, member.PrvCusID);
        var orderNo = type == "Temp" && !string.IsNullOrEmpty(lastOrderNo)
            ? lastOrderNo
            : FrontOfficeRules.NextNumber(lastOrderNo, prefix, prefix.Length, 5, prefix);

        // R16 invoice number
        var invoice = FrontOfficeRules.NextNumber(await tx.GetMaxSaleInvoiceAsync(), FrontOfficeRules.ShopId, FrontOfficeRules.ShopId.Length, 7, FrontOfficeRules.ShopId);

        var counterId = request.CounterId ?? string.Empty;
        var tableName = check.Table.TableName ?? string.Empty;
        var areaName = check.Area.AreaName;

        var lines = new List<SaleLineWrite>();
        var raws = new List<RawLine>();
        decimal totalCost = 0, totalRpu = 0;

        // Lookups repeat across the lines of one order (the same item, option, addon or raw material);
        // nothing is written before the plan is built, so each answer is read once per order.
        var itemCache = new Dictionary<string, ItemLookupRow?>(StringComparer.OrdinalIgnoreCase);
        async Task<ItemLookupRow?> FindItem(string id)
        {
            if (!itemCache.TryGetValue(id, out var it)) itemCache[id] = it = await tx.FindItemAsync(id);
            return it;
        }

        var optionCache = new Dictionary<string, OptionLookupRow?>(StringComparer.OrdinalIgnoreCase);
        async Task<OptionLookupRow?> FindOption(string id)
        {
            if (!optionCache.TryGetValue(id, out var it)) optionCache[id] = it = await tx.FindOptionAsync(id);
            return it;
        }

        var addonCache = new Dictionary<string, AddonLookupRow?>(StringComparer.OrdinalIgnoreCase);
        async Task<AddonLookupRow?> FindAddon(string id)
        {
            if (!addonCache.TryGetValue(id, out var it)) addonCache[id] = it = await tx.FindAddonAsync(id);
            return it;
        }

        var recipeCache = new Dictionary<(string Kind, string Id), List<RecipeRow>>();
        async Task<List<RecipeRow>> GetRecipes(string kind, string id, Func<string, Task<List<RecipeRow>>> load)
        {
            if (!recipeCache.TryGetValue((kind, id), out var it)) recipeCache[(kind, id)] = it = await load(id);
            return it;
        }

        var stockCache = new Dictionary<(int RawMaterialId, string Department), List<KitchenStockRow>>();
        async Task<List<KitchenStockRow>> GetKitchenStock(int rawMaterialId, string department)
        {
            if (!stockCache.TryGetValue((rawMaterialId, department), out var it))
                stockCache[(rawMaterialId, department)] = it = await tx.GetKitchenStockAsync(rawMaterialId, department);
            return it;
        }

        foreach (var d in check.Rows)
        {
            var isComplimentary = d.CategoryId == FrontOfficeRules.ComplimentaryCategoryId;
            var sale = new SaleLineWrite
            {
                OrderNo = orderNo,
                SaleDT = saleDt,
                ItemId = d.ItemId,
                ItemSL = d.ItemSl,
                OptionsID = d.OptionsId,
                OptionsGroupName = d.OptionsGroupName,
                AddonsID = d.AddonsId,
                ItemName = d.ItemName,
                SQty = d.Qty,
                ShopID = FrontOfficeRules.ShopId,
                IsHappyHourPrice = d.IsHappyHourPrice,
                CounterID = counterId,
                PrvCusID = member.PrvCusID,
                TblNo = tableName,
                Waiter = waiter.WaiterID,
                KOT = orderNo,
                UserId = userId,
                Instruction = d.Instruction,
                InstructionIDs = d.InstructionIds,
                IsInvoicePrint = isInvoicePrint,
                Area = areaName,
                Priority = d.Priority,
                Department = d.Department
            };

            // R5
            if (isComplimentary && !(d.IsOptionLine && d.Rpu > 0))
            {
                sale.RPU = 0;
                sale.TotalAmt = 0;
                sale.ContinentalRPU = d.Rpu;
            }
            else
            {
                sale.RPU = d.Rpu;
                sale.TotalAmt = sale.RPU * sale.SQty;
                sale.ContinentalRPU = 0;
            }

            // R7 (ScAmt holds SD); service charge is always on (the checkbox is hidden and checked)
            sale.ScAmt = decimal.Round(sale.TotalAmt * d.Sd / 100, 2);
            sale.Sc = d.Sd;
            sale.ServiceCharge = decimal.Round(sale.TotalAmt * d.ServiceChargePercent / 100, 2);
            sale.TotalCost = d.Cpu * sale.SQty;
            sale.VAT = decimal.Round(sale.TotalAmt * d.Vat / 100, 2);
            sale.VATPrcnt = d.Vat;

            // R9/R10 raw materials and recipe cost
            decimal itemWiseCpu = 0;
            List<RecipeRow>? recipes = null;
            string? isPreparation = null;
            var prepQtyIsSaleQty = false;

            if (d.AddonsId.Length > 0)
            {
                var addon = await FindAddon(d.AddonsId);
                if (addon?.IsInventory == true)
                {
                    var item = await FindItem(d.ItemId);
                    recipes = await GetRecipes("Addon", d.AddonsId, tx.GetAddonRecipesAsync);
                    if (recipes.Count == 0) return (null, "Addons Recipe is not configured, when inventory is on for this addons :" + addon.AddonsName);
                    isPreparation = item?.isPreProductionItem;
                }
            }
            else if (d.OptionsId.Length > 0)
            {
                var option = await FindOption(d.OptionsId);
                var item = await FindItem(d.ItemId);
                if (option?.IsInventory == true)
                {
                    recipes = await GetRecipes("Option", d.OptionsId, tx.GetOptionRecipesAsync);
                    if (recipes.Count == 0) return (null, "Option Recipe is not configured, when inventory is on for this options :" + option.OptionsName);
                    isPreparation = item?.isPreProductionItem;
                }
            }
            else
            {
                ItemLookupRow? item = d.ItemId == FrontOfficeRules.OpenItemId
                    ? new ItemLookupRow { Item_id = d.ItemId, IsInventory = "N", isPreProductionItem = "N" }
                    : await FindItem(d.ItemId);
                if (item == null) return (null, $"Item {d.ItemId} is not available.");

                if (item.IsInventory == "Y")
                {
                    recipes = await GetRecipes("Item", d.ItemId, tx.GetItemRecipesAsync);
                    if (recipes.Count == 0) return (null, "Item Recipe is not configured, when inventory is on for this Item :" + item.Item_name);
                    if (item.isPreProductionItem == "Y")
                    {
                        isPreparation = item.isPreProductionItem;
                        prepQtyIsSaleQty = true;
                    }
                }
            }

            if (recipes != null)
            {
                foreach (var r in recipes)
                {
                    var perUnit = (r.RecipeQty ?? 0) * (r.StandardQty ?? 0);
                    var cpu = r.ReceipeCPU ?? 0;
                    raws.Add(new RawLine
                    {
                        ItemId = d.ItemId,
                        OptionsId = d.OptionsId,
                        AddonsId = d.AddonsId,
                        RawMaterialId = r.RawMaterialID,
                        // a pre-production item takes its own quantity from the kitchen production
                        SQty = prepQtyIsSaleQty ? sale.SQty : perUnit * sale.SQty,
                        Cpu = perUnit * sale.SQty * cpu,
                        SaleDT = saleDt,
                        Department = r.Department ?? string.Empty,
                        IsPreparation = isPreparation
                    });
                    itemWiseCpu += (r.StandardQty ?? 0) * (r.RecipeQty ?? 0) * cpu;
                }
            }

            sale.CPU = itemWiseCpu;
            lines.Add(sale);
            totalCost += sale.CPU * sale.SQty;
            if (!isComplimentary || d.IsOptionLine) totalRpu += d.Rpu * d.Qty;
        }

        // R8
        var scAmt = lines.Sum(k => k.ScAmt);
        var netAmt = totalRpu + lines.Sum(k => k.ScAmt + k.ServiceCharge + k.VAT);
        var prvBalance = await tx.GetBalanceAsync(member.PrvCusID);
        var balanceAmount = Math.Round(netAmt, 2, MidpointRounding.AwayFromZero);   // NetAmt.ToString("0.00")
        var newBalance = prvBalance - balanceAmount;

        foreach (var line in lines)
        {
            line.Invoice = invoice;
            line.NetAmt = netAmt;
            line.PrvBalance = prvBalance;
            line.NewBalance = newBalance;
        }

        var plan = new OrderWritePlan
        {
            Now = now,
            OrderFrom = FrontOfficeRules.OrderFrom,
            Lines = lines,
            Summary = new SaleSummaryWrite
            {
                Invoice = invoice,
                OrderNo = orderNo,
                SaleDT = saleDt,
                TotalCost = totalCost,
                TotalAmt = totalRpu,
                VAT = lines.Sum(k => k.VAT),
                ScAmt = scAmt,
                ServiceCharge = lines.Sum(k => k.ServiceCharge),
                NetAmt = netAmt,
                PaidAmt = netAmt,
                ShopID = FrontOfficeRules.ShopId,
                CounterID = counterId,
                PrvCusID = member.PrvCusID,
                TblNo = tableName,
                Waiter = waiter.WaiterName,
                WaiterID = waiter.WaiterID,
                KOT = orderNo,
                UserId = userId,
                Area = areaName,
                PrvBalance = prvBalance,
                NewBalance = newBalance,
                ChairId = check.Rows[0].ChairId ?? string.Empty,
                ServiceChargeId = check.ServiceType.Id
            }
        };

        // R10 pre-production items: first raw row of each item decides
        foreach (var first in raws.GroupBy(k => k.ItemId).Select(g => g.First()))
        {
            if (first.IsPreparation != "Y") continue;
            var batches = await tx.GetPrepProductionAsync(first.ItemId);
            var orderQty = first.SQty;
            if (batches.Sum(k => k.ItemQty ?? 0) < orderQty) return (null, "Item is not available in kitchen stock");
            foreach (var b in batches)
            {
                if (orderQty <= 0) continue;
                var qty = b.ItemQty ?? 0;
                if (qty >= orderQty)
                {
                    plan.PrepUpdates.Add(new PrepProductionUpdate { Id = b.ID, Take = orderQty });
                    orderQty = 0;
                }
                else
                {
                    plan.PrepUpdates.Add(new PrepProductionUpdate { Id = b.ID, Take = null });
                    orderQty -= qty;
                }
            }
        }

        // R9 raw material stock, checked against the stock before this order (as the desktop's batch does)
        var expireMode = await tx.IsRawMaterialExpireAsync();
        var grouped = raws
            .GroupBy(r => new { r.ItemId, r.OptionsId, r.AddonsId, r.RawMaterialId })
            .Select(g => new
            {
                g.Key.ItemId, g.Key.OptionsId, g.Key.AddonsId, g.Key.RawMaterialId,
                SQty = g.Sum(x => x.SQty),
                Cpu = g.Sum(x => x.Cpu),
                g.First().Department,
                g.First().IsPreparation,
                First = g.First()
            })
            .ToList();

        foreach (var item in grouped)
        {
            if (item.IsPreparation == "Y") continue;

            var stock = await GetKitchenStock(item.RawMaterialId, item.Department);
            if (expireMode)
            {
                if (stock.Count == 0 || stock.Sum(k => k.vBalQty) < item.SQty)
                    return (null, "Raw Material Stock is not available in kitchen stock - " + await tx.GetRawMaterialNameAsync(item.RawMaterialId));
            }
            else if (stock.Count == 0)
            {
                return (null, "Raw Material is not available in kitchen stock - " + await tx.GetRawMaterialNameAsync(item.RawMaterialId));
            }

            var latest = stock.Where(m => m.ID == item.RawMaterialId).OrderByDescending(o => o.vExpireDate).FirstOrDefault();
            if (latest == null)
                return (null, "Raw Material is not available in kitchen stock - " + await tx.GetRawMaterialNameAsync(item.RawMaterialId));

            plan.StockUpdates.Add(new KitchenStockUpdate { RawMaterialId = item.RawMaterialId, Qty = item.SQty, ExpireDate = latest.vExpireDate, ShopId = item.Department });
            plan.RawMaterials.Add(new SaleRawMaterialWrite
            {
                Invoice = invoice,
                SaleDT = item.First.SaleDT,
                RawMaterialId = item.RawMaterialId,
                RawMaterialSQty = item.SQty,
                RawMaterialCPU = item.Cpu,
                ItemId = item.ItemId,
                OptionsID = item.OptionsId,
                AddonsID = item.AddonsId,
                Department = item.First.Department,
                ExpireDate = latest.vExpireDate
            });
        }

        return (plan, string.Empty);
    }

    private sealed class RawLine
    {
        public string ItemId { get; init; } = string.Empty;
        public string OptionsId { get; init; } = string.Empty;
        public string AddonsId { get; init; } = string.Empty;
        public int RawMaterialId { get; init; }
        public decimal SQty { get; init; }
        public decimal Cpu { get; init; }
        public DateTime SaleDT { get; init; }
        public string Department { get; init; } = string.Empty;
        public string? IsPreparation { get; init; }
    }
}
