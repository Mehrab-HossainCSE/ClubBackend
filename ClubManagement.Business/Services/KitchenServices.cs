using System.Globalization;
using ClubManagement.Business.FrontOffice;
using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.FrontOffice;
using ClubManagement.Models.Responses;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace ClubManagement.Business.Services;

/// <summary>
/// Kitchen Display: legacy frmKitchenDisplay with its KOT cards in three columns (New, In progress, Completed) and
/// frmModify for Modify / Reject. Decisions for the web:
///  - a user sees the kitchen set on their user (UsersSM.KitchenId), as legacy; admins and the development super
///    user may choose any kitchen;
///  - a card moves only from the status it showed (another screen may have moved it meanwhile); legacy set the new
///    status whatever it was;
///  - Modify / Reject only while the KOT is NEW (legacy showed those buttons only on new cards) and void with the
///    legacy reason "Rejected by Chef" through the same void as the Front Office (SP_VoidInvoice,
///    sp_voidItemRawMaterialAdjust, previous-day and member-paid checks);
///  - a voided item's options AND add-ons follow it (legacy let options follow but left add-ons billed);
///  - no push notification to the waiter's phone: legacy used the retired FCM legacy API.
/// </summary>
public class KitchenDisplayService : IKitchenDisplayService
{
    /// <summary>Same lock as the Front Office void, so credit invoice numbers never collide.</summary>
    private const string VoidLock = "ClubManagement.FrontOffice.VoidInvoice";
    private const string VoidReason = "Rejected by Chef";
    private const string Stale = "This order was already moved or is no longer open in this kitchen. The screen has been refreshed.";
    private const string NoKitchen = "No kitchen is set for your user. Ask an admin to set one in User Setup.";

    private readonly IKitchenDisplayRepository _repo;
    private readonly IUserMenuRepository _access;
    private readonly IFrontOfficeRepository _frontOffice;
    private readonly IFrontOfficeTransactionFactory _transactions;
    private readonly TimeProvider _clock;
    private readonly ILogger<KitchenDisplayService> _logger;

    public KitchenDisplayService(IKitchenDisplayRepository repo, IUserMenuRepository access, IFrontOfficeRepository frontOffice,
        IFrontOfficeTransactionFactory transactions, TimeProvider clock, ILogger<KitchenDisplayService> logger)
    {
        _repo = repo;
        _access = access;
        _frontOffice = frontOffice;
        _transactions = transactions;
        _clock = clock;
        _logger = logger;
    }

    private DateTime Now => _clock.GetLocalNow().DateTime;

    public async Task<Result<KitchenDisplayResponse>> GetAsync(int? kitchenId, string userId, bool isSuperUser)
    {
        var (kitchen, canChoose, error) = await ResolveKitchenAsync(kitchenId, userId, isSuperUser, required: false);
        if (error is not null)
            return Result<KitchenDisplayResponse>.Fail(error);

        var kitchens = await _repo.GetKitchensAsync();
        var response = new KitchenDisplayResponse
        {
            KitchenId = kitchen,
            KitchenName = kitchens.FirstOrDefault(k => k.Id == kitchen)?.Name ?? string.Empty,
            CanChooseKitchen = canChoose,
            Kitchens = canChoose ? kitchens : new(),
            LoadedAt = Now
        };
        if (kitchen is null)
            return Result<KitchenDisplayResponse>.Success(response);

        var (kots, lines) = await _repo.GetOpenKotsAsync(kitchen.Value, Now);
        var linesByKot = lines.GroupBy(l => l.Kot, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var orders = new List<KitchenOrderDto>();
        var customerOf = new Dictionary<KitchenOrderDto, string>();
        foreach (var k in kots.OrderBy(k => k.Kot, StringComparer.Ordinal))
        {
            if (!linesByKot.TryGetValue(k.Kot, out var kotLines))
                continue;
            var items = kotLines.Select(l => new KitchenOrderItemDto
            {
                ItemName = l.ItemName?.Trim() ?? string.Empty,
                Qty = IsOptionParent(l) ? 0 : l.SQty - l.RQty,
                IsVoided = l.RQty > 0 && l.SQty - l.RQty <= 0,
                IsExtra = !string.IsNullOrEmpty(l.OptionsId) || !string.IsNullOrEmpty(l.AddonsId)
            }).ToList();
            // Legacy drops a KOT whose quantities add up to 0 (everything voided).
            if (items.Sum(i => i.Qty) == 0)
                continue;

            var first = kotLines[0];
            var order = new KitchenOrderDto
            {
                Kot = k.Kot,
                KotNumber = KotNumber(k.Kot),
                Status = k.KotStatus?.Trim().ToUpperInvariant() ?? string.Empty,
                Invoice = first.Invoice?.Trim() ?? string.Empty,
                ServeDate = k.ServeDate,
                OrderFrom = k.OrderFrom?.Trim() ?? string.Empty,
                Area = first.Area?.Trim() ?? string.Empty,
                TableNo = first.TblNo?.Trim() ?? string.Empty,
                Items = items
            };
            orders.Add(order);
            customerOf[order] = first.PrvCusId?.Trim() ?? string.Empty;
        }

        var headers = (await _repo.GetHeadersAsync(orders.Select(o => o.Invoice).Where(i => i.Length > 0).Distinct().ToList()))
            .GroupBy(h => h.Invoice.Trim(), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var members = (await _repo.GetMembersAsync(customerOf.Values.Where(p => p.Length > 0).Distinct().ToList()))
            .GroupBy(m => m.PrvCusId.Trim(), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        foreach (var o in orders)
        {
            if (headers.TryGetValue(o.Invoice, out var h))
            {
                o.SaleDate = h.SaleDT;
                o.ServiceName = h.ServiceName?.Trim() ?? string.Empty;
            }
            if (members.TryGetValue(customerOf[o], out var m))
            {
                o.MembershipNo = m.MembershipNo?.Trim() ?? string.Empty;
                o.MemberName = m.CusName?.Trim() ?? string.Empty;
            }
        }

        response.Orders = orders;
        return Result<KitchenDisplayResponse>.Success(response);
    }

    // btnAccept_Click: NEW -> PROCESSING -> COMPLETE -> DELIVERED.
    public async Task<Result> AdvanceAsync(AdvanceKotRequest request, string userId, bool isSuperUser)
    {
        var (kitchen, _, error) = await ResolveKitchenAsync(request.KitchenId, userId, isSuperUser, required: true);
        if (error is not null)
            return Result.Fail(error);

        var kot = request.Kot?.Trim() ?? string.Empty;
        var from = request.FromStatus?.Trim().ToUpperInvariant() ?? string.Empty;
        var to = KotStatuses.Next(from);
        if (kot.Length == 0)
            return Result.Fail("Select an order.");
        if (to is null)
            return Result.Fail(Stale);

        return await _repo.AdvanceAsync(kot, from, to, kitchen!.Value, userId) == KotAdvanceStatus.Moved
            ? Result.Success(to switch
            {
                KotStatuses.Processing => $"KOT {KotNumber(kot)}: processing started.",
                KotStatuses.Complete => $"KOT {KotNumber(kot)}: processing complete.",
                _ => $"KOT {KotNumber(kot)} served."
            })
            : Result.Fail(Stale);
    }

    // frmModify.LoadGrid
    public async Task<Result<KitchenVoidLinesResponse>> GetVoidLinesAsync(string kot, int? kitchenId, string userId, bool isSuperUser)
    {
        var (kitchen, _, error) = await ResolveKitchenAsync(kitchenId, userId, isSuperUser, required: true);
        if (error is not null)
            return Result<KitchenVoidLinesResponse>.Fail(error);

        kot = kot?.Trim() ?? string.Empty;
        var (invoice, problem) = await FindNewKotInvoiceAsync(kot, kitchen!.Value);
        if (problem is not null)
            return Result<KitchenVoidLinesResponse>.Fail(problem);

        var lines = await _repo.GetVoidLinesAsync(invoice!, kitchen.Value);
        if (lines.Count == 0)
            return Result<KitchenVoidLinesResponse>.Fail("No data for void");

        return Result<KitchenVoidLinesResponse>.Success(new KitchenVoidLinesResponse
        {
            Kot = kot,
            Invoice = invoice!,
            Lines = lines.Select(l => new KitchenVoidLineDto
            {
                ItemId = l.ItemId?.Trim() ?? string.Empty,
                ItemSl = l.ItemSl,
                ItemName = l.ItemName?.Trim() ?? string.Empty,
                Qty = l.SQty,
                IsExtra = IsExtra(l)
            }).ToList()
        });
    }

    // frmModify.btnUpdate_Click -> FrmVoidUserPermission.VoidInvoice (no authoriser sign-in from the kitchen, as legacy).
    public async Task<Result> VoidAsync(KitchenVoidRequest request, string userId, bool isSuperUser)
    {
        var (kitchen, _, error) = await ResolveKitchenAsync(request.KitchenId, userId, isSuperUser, required: true);
        if (error is not null)
            return Result.Fail(error);

        var kot = request.Kot?.Trim() ?? string.Empty;
        var (invoice, problem) = await FindNewKotInvoiceAsync(kot, kitchen!.Value);
        if (problem is not null)
            return Result.Fail(problem);
        if (!request.IsReject && request.Lines.Count == 0)
            return Result.Fail("No Item Selected for Void");

        // VoidInvoice: previous-day and member-paid checks (D7 reproduced: sale date against the calendar date).
        var open = (await _frontOffice.GetSaleLinesForVoidAsync(invoice!)).Where(m => (m.SQty ?? 0) > (m.rQty ?? 0)).ToList();
        if (open.Count == 0)
            return Result.Fail("No data for void");
        var saleDate = open[0].SaleDT?.Date ?? DateTime.MinValue;
        if (saleDate != Now.Date)
            return Result.Fail("Can not void Previous Day's Invoice. Sale Date is '" + saleDate.ToString("M/d/yyyy h:mm:ss tt", CultureInfo.InvariantCulture) + "'");
        if (open[0].isMemberPaid == true)
            return Result.Fail("Can not void, Because Member already paid for this invoice");

        try
        {
            using var tx = await _transactions.BeginAsync();
            await tx.AcquireLockAsync(VoidLock);

            // Read after taking the lock, so a void that finished meanwhile is seen.
            var lines = await _repo.GetVoidLinesAsync(invoice!, kitchen.Value);
            var items = lines.Where(l => !IsExtra(l)).ToList();
            if (items.Count == 0)
                return Result.Fail("No data for void");

            List<KitchenVoidLineRow> selected;
            if (request.IsReject)
            {
                selected = items;
            }
            else
            {
                var keys = request.Lines.Select(k => (Id: k.ItemId.Trim(), k.ItemSl)).Distinct().ToList();
                selected = items.Where(l => keys.Any(k => string.Equals(k.Id, l.ItemId?.Trim(), StringComparison.OrdinalIgnoreCase) && k.ItemSl == l.ItemSl)).ToList();
                if (selected.Count == 0)
                    return Result.Fail("No Item Selected for Void");
                if (selected.Count < keys.Count)
                    return Result.Fail("Some of the selected items were already voided. Close this window and try again.");
            }

            var writes = new List<VoidLineWrite>();
            foreach (var s in selected)
            {
                writes.Add(new VoidLineWrite
                {
                    CounterId = string.Empty,
                    UserId = userId,
                    PrvCusID = string.Empty,
                    ItemId = s.ItemId ?? string.Empty,
                    ItemSL = s.ItemSl,
                    OptionsID = string.Empty,
                    AddonsID = string.Empty,
                    Invoice = invoice!,
                    VQty = ToQty(s.SQty)
                });
                // The item's options and add-ons follow it, the whole line each (legacy: o.SQty / s.SQty * s.SQty).
                foreach (var o in lines.Where(o => IsExtra(o) && o.ItemSl == s.ItemSl &&
                                                   string.Equals(o.ItemId?.Trim(), s.ItemId?.Trim(), StringComparison.OrdinalIgnoreCase)))
                {
                    writes.Add(new VoidLineWrite
                    {
                        CounterId = o.CounterId ?? string.Empty,
                        UserId = o.UserId ?? string.Empty,
                        PrvCusID = o.PrvCusId ?? string.Empty,
                        ItemId = o.ItemId ?? string.Empty,
                        ItemSL = o.ItemSl,
                        OptionsID = o.OptionsId ?? string.Empty,
                        AddonsID = o.AddonsId ?? string.Empty,
                        Invoice = invoice!,
                        VQty = ToQty(o.SQty)
                    });
                }
            }

            var creditInvoice = FrontOfficeRules.NextNumber(await tx.GetMaxVoidInvoiceAsync(FrontOfficeRules.ShopId),
                "CR" + FrontOfficeRules.ShopId, 5, 7, "CR" + FrontOfficeRules.ShopId);
            await tx.WriteVoidAsync(invoice!, creditInvoice, writes, FrontOfficeRules.VoidCounterId, userId, VoidReason);
            tx.Commit();
            return Result.Success($"Invoice Voided Successfully.... Credit invoice {creditInvoice}.");
        }
        catch (Exception ex) when (ex is SqlException or InvalidOperationException)
        {
            _logger.LogWarning(ex, "Kitchen void failed for KOT {Kot}", kot);
            return Result.Fail("The void did not go through: " + ex.Message);
        }
    }

    /// <summary>The KOT's invoice in this kitchen, when the KOT is still NEW.</summary>
    private async Task<(string? Invoice, string? Problem)> FindNewKotInvoiceAsync(string kot, int kitchen)
    {
        if (kot.Length == 0)
            return (null, "Select an order.");
        var status = await _repo.GetKotStatusAsync(kot);
        if (status is null)
            return (null, "This order was not found. The screen has been refreshed.");
        if (!string.Equals(status.Trim(), KotStatuses.New, StringComparison.OrdinalIgnoreCase))
            return (null, "This order is already being prepared, so it can't be changed from the kitchen any more.");
        var invoice = await _repo.GetKotInvoiceAsync(kot, kitchen);
        return invoice is null ? (null, "Invoice not found") : (invoice.Trim(), null);
    }

    /// <summary>
    /// The kitchen to use. Without a choice: the user's own kitchen (admins with none pick one on the page).
    /// A user who may not choose can only ask for their own kitchen.
    /// </summary>
    private async Task<(int? Kitchen, bool CanChoose, string? Error)> ResolveKitchenAsync(int? requested, string userId, bool isSuperUser, bool required)
    {
        var canChoose = isSuperUser || (await _access.GetAccessAsync(userId))?.IsAdmin == true;
        var own = await _repo.GetUserKitchenAsync(userId);

        if (requested is null)
        {
            if (own is null && (required || !canChoose))
                return (null, canChoose, canChoose ? "Select a kitchen." : NoKitchen);
            return (own, canChoose, null);
        }
        if (!canChoose && requested != own)
            return (null, false, "Permission Deny");
        if (canChoose && requested != own && (await _repo.GetKitchensAsync()).All(k => k.Id != requested))
            return (null, canChoose, "Select a kitchen from the list.");
        return (requested, canChoose, null);
    }

    private static bool IsOptionParent(KotLineRow l) =>
        string.Equals(l.IsOptionsAvailable?.Trim(), "Y", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(l.OptionsId);

    private static bool IsExtra(KitchenVoidLineRow l) => !string.IsNullOrEmpty(l.OptionsId) || !string.IsNullOrEmpty(l.AddonsId);

    private static int ToQty(decimal qty) => (int)Math.Round(qty, 0, MidpointRounding.AwayFromZero);

    /// <summary>Legacy: Convert.ToInt32(KOT's last 4 characters); the whole KOT when those are not digits.</summary>
    public static string KotNumber(string kot)
    {
        var tail = kot.Length >= 4 ? kot[^4..] : kot;
        return int.TryParse(tail, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n.ToString(CultureInfo.InvariantCulture) : kot;
    }
}

/// <summary>
/// Item Order Hold: legacy frmItemOrderHold. Every item, with Active / Hold (Items.IsActive 'Y' / 'N'); changes are
/// kept on the page until Save, which writes them in one transaction. Only IsActive is written, as legacy.
/// </summary>
public class ItemOrderHoldService : IItemOrderHoldService
{
    private readonly IItemOrderHoldRepository _repo;

    public ItemOrderHoldService(IItemOrderHoldRepository repo)
    {
        _repo = repo;
    }

    public Task<List<ItemHoldDto>> GetAsync() => _repo.GetItemsAsync();

    public async Task<Result> SaveAsync(SaveItemHoldRequest request)
    {
        // The last change of an item wins.
        var changes = (request.Changes ?? new())
            .Where(c => !string.IsNullOrWhiteSpace(c.ItemId))
            .GroupBy(c => c.ItemId.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new ItemHoldChange { ItemId = g.Key, IsActive = g.Last().IsActive })
            .ToList();
        if (changes.Count == 0)
            return Result.Fail("There are no changes to save.");

        var missing = await _repo.SaveAsync(changes);
        if (missing.Count > 0)
            return Result.Fail($"Item {string.Join(", ", missing)} was not found. Nothing was saved; reload the page and try again.");

        var held = changes.Count(c => !c.IsActive);
        var active = changes.Count - held;
        return Result.Success($"Saved: {Plural(held, "item")} on hold, {Plural(active, "item")} active.");
    }

    private static string Plural(int n, string noun) => $"{n} {noun}{(n == 1 ? "" : "s")}";
}
