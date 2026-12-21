using System.Globalization;
using ClubManagement.Business.FrontOffice;
using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.Common;
using ClubManagement.Models.FrontOffice;
using ClubManagement.Models.Responses;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ClubManagement.Business.Services;

/// <summary>FrmVoidInvoice, FrmVoidUserPermission and ReprintInvoice of the desktop.</summary>
public class VoidService : IVoidService
{
    private const string VoidLock = "ClubManagement.FrontOffice.VoidInvoice";

    private readonly IFrontOfficeRepository _repo;
    private readonly IFrontOfficeTransactionFactory _transactions;
    private readonly TimeProvider _clock;
    private readonly ILogger<VoidService> _logger;
    private readonly DevSuperUserSettings _superUser;

    public VoidService(IFrontOfficeRepository repo, IFrontOfficeTransactionFactory transactions, TimeProvider clock,
        ILogger<VoidService> logger, IOptions<DevSuperUserSettings> superUser)
    {
        _repo = repo;
        _transactions = transactions;
        _clock = clock;
        _logger = logger;
        _superUser = superUser.Value;
    }

    private DateTime Now => _clock.GetLocalNow().DateTime;

    // FrmVoidInvoice.GetNetAmountByInvoiceID
    public async Task<Result<VoidInvoiceResponse>> GetInvoiceAsync(string invoice)
    {
        invoice = invoice.Trim();
        var all = await _repo.GetSaleLinesForVoidAsync(invoice);
        if (all.Count == 0) return Result<VoidInvoiceResponse>.Fail("Invoice not found");

        var open = all.Where(m => (m.SQty ?? 0) > (m.rQty ?? 0)).ToList();
        if (open.Count == 0) return Result<VoidInvoiceResponse>.Fail("All item is already void");

        var response = new VoidInvoiceResponse
        {
            Invoice = invoice,
            Lines = open.Select(ToDto).ToList(),
            Reasons = await _repo.GetVoidReasonsAsync()
        };
        var member = await _repo.GetActiveMemberAsync(open[0].PrvCusID ?? string.Empty);
        if (member != null)
        {
            response.MemberName = member.CusName ?? string.Empty;
            response.CardMembership = member.CardNo + " / " + member.MembershipNo;
        }
        return Result<VoidInvoiceResponse>.Success(response);
    }

    private static VoidLineDto ToDto(SaleLineRow s) => new()
    {
        ItemId = s.Item_id ?? string.Empty,
        ItemSl = s.ItemSL ?? 0,
        OptionsId = s.OptionsID ?? string.Empty,
        AddonsId = s.AddonsID ?? string.Empty,
        ItemName = s.ItemName ?? string.Empty,
        Rpu = s.RPU ?? 0,
        SQty = s.SQty ?? 0,
        RQty = s.rQty ?? 0,
        ServiceCharge = s.ServiceCharge ?? 0,
        ScAmt = s.ScAmt ?? 0
    };

    // FrmVoidInvoice.btnVoid_Click → FrmVoidUserPermission.UserLogin → VoidInvoice
    public async Task<Result<VoidResponse>> VoidAsync(VoidRequest request, string userId)
    {
        var invoice = request.Invoice.Trim();
        var all = await _repo.GetSaleLinesForVoidAsync(invoice);
        var open = all.Where(m => (m.SQty ?? 0) > (m.rQty ?? 0)).ToList();
        if (open.Count == 0) return Result<VoidResponse>.Fail("No data for void");
        if (string.IsNullOrWhiteSpace(request.Reason)) return Result<VoidResponse>.Fail("Select Void Reason");
        // D3 reproduced: the kitchen status never blocks a void.

        var voidLines = new List<VoidLineWrite>();
        foreach (var selected in request.Lines)
        {
            var s = open.FirstOrDefault(m =>
                string.Equals(m.Item_id, selected.ItemId, StringComparison.OrdinalIgnoreCase) &&
                (m.ItemSL ?? 0) == selected.ItemSl &&
                string.IsNullOrEmpty(m.OptionsID) &&
                string.Equals(m.AddonsID ?? string.Empty, selected.AddonsId ?? string.Empty, StringComparison.OrdinalIgnoreCase));
            if (s == null) return Result<VoidResponse>.Fail("No Item Selected for Void");

            var sqty = (int)(s.SQty ?? 0);
            if (selected.VoidQty > sqty) return Result<VoidResponse>.Fail("Void Qty can not grater then sale qty");

            voidLines.Add(new VoidLineWrite
            {
                CounterId = string.Empty,
                UserId = userId,
                PrvCusID = string.Empty,
                ItemId = s.Item_id ?? string.Empty,
                ItemSL = s.ItemSL ?? 0,
                OptionsID = string.Empty,
                AddonsID = s.AddonsID ?? string.Empty,
                Invoice = invoice,
                VQty = selected.VoidQty
            });

            // The options of the same item line follow, in proportion (also when an addon is selected, as on the desktop).
            foreach (var o in open.Where(m => m.Item_id == s.Item_id && m.ItemSL == s.ItemSL && !string.IsNullOrEmpty(m.OptionsID)))
            {
                var qty = s.SQty is > 0 ? (o.SQty ?? 0) / s.SQty.Value * selected.VoidQty : 0;
                voidLines.Add(new VoidLineWrite
                {
                    CounterId = o.CounterID ?? string.Empty,
                    UserId = o.UserId ?? string.Empty,
                    PrvCusID = o.PrvCusID ?? string.Empty,
                    ItemId = o.Item_id ?? string.Empty,
                    ItemSL = o.ItemSL ?? 0,
                    OptionsID = o.OptionsID ?? string.Empty,
                    AddonsID = o.AddonsID ?? string.Empty,
                    Invoice = invoice,
                    VQty = (int)Math.Round(qty, 0, MidpointRounding.AwayFromZero)
                });
            }
        }
        if (voidLines.Count == 0) return Result<VoidResponse>.Fail("No Item Selected for Void");

        // FrmVoidUserPermission: the authoriser signs in with a waiter account that has void permission.
        // The development super user (Development only) may authorise too.
        if (!_superUser.Matches(request.AuthUserName, request.AuthPassword))
        {
            var authoriser = await _repo.FindActiveWaiterAsync(request.AuthUserName.Trim(), request.AuthPassword);
            if (authoriser == null) return Result<VoidResponse>.Fail("Invaild User");
            var permission = await _repo.FindWaiterByLoginAsync(request.AuthUserName.Trim());
            if (!string.Equals(permission?.IsVoidPermission?.Trim(), "Y", StringComparison.OrdinalIgnoreCase))
                return Result<VoidResponse>.Fail("Permission Deny");
        }

        // D7 reproduced: the 04:00-adjusted sale date is compared with the calendar date
        var saleDate = open[0].SaleDT?.Date ?? DateTime.MinValue;
        if (saleDate != Now.Date)
            return Result<VoidResponse>.Fail("Can not void Previous Day's Invoice. Sale Date is '" + saleDate.ToString("M/d/yyyy h:mm:ss tt", CultureInfo.InvariantCulture) + "'");
        if (open[0].isMemberPaid == true)
            return Result<VoidResponse>.Fail("Can not void, Because Member already paid for this invoice");

        try
        {
            using var tx = await _transactions.BeginAsync();
            await tx.AcquireLockAsync(VoidLock);
            var creditInvoice = FrontOfficeRules.NextNumber(await tx.GetMaxVoidInvoiceAsync(FrontOfficeRules.ShopId), "CR" + FrontOfficeRules.ShopId, 5, 7, "CR" + FrontOfficeRules.ShopId);
            await tx.WriteVoidAsync(invoice, creditInvoice, voidLines, FrontOfficeRules.VoidCounterId, userId, request.Reason.Trim());
            tx.Commit();

            var result = Result<VoidResponse>.Success(new VoidResponse { CreditInvoice = creditInvoice });
            result.Messages.Add("Invoice Voided Successfully....");
            return result;
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
        {
            _logger.LogWarning(ex, "Void failed for invoice {Invoice}", invoice);
            return Result<VoidResponse>.Fail("Error: " + ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            // sp_voidItemRawMaterialAdjust rolls back the whole transaction when it fails
            _logger.LogWarning(ex, "Void failed for invoice {Invoice}", invoice);
            return Result<VoidResponse>.Fail("Error: " + ex.Message);
        }
    }

    // FrmVoidInvoice.PrintInvoice
    public async Task<Result> PrintVoidAsync(string invoice)
    {
        invoice = invoice.Trim();
        if (!await _repo.IsVoidedAsync(invoice)) return Result.Fail("Invoice not void yet");
        await _repo.MarkVoidInvoiceForPrintAsync(invoice);
        return Result.Success("Print Command Send");
    }

    private async Task<bool> CanReprintAsync(string userId, bool isSuperUser)
    {
        if (isSuperUser) return true;
        var waiter = await _repo.FindWaiterByLoginAsync(userId);
        return string.Equals(waiter?.IsReprintPermission?.Trim(), "Y", StringComparison.OrdinalIgnoreCase);
    }

    // ReprintInvoice.LoadInvoice
    public async Task<Result<List<ReprintSearchItem>>> SearchReprintAsync(string userId, DateTime from, DateTime to, string? card, bool isSuperUser = false)
    {
        if (!await CanReprintAsync(userId, isSuperUser)) return Result<List<ReprintSearchItem>>.Fail("Permission Deny");
        var items = await _repo.SearchInvoicesForReprintAsync(from, to, card?.Trim() ?? string.Empty);
        return Result<List<ReprintSearchItem>>.Success(items);
    }

    // ReprintInvoice.PrintInvoice
    public async Task<Result> ReprintAsync(string userId, ReprintRequest request, bool isSuperUser = false)
    {
        if (!await CanReprintAsync(userId, isSuperUser)) return Result.Fail("Permission Deny");
        var affected = await _repo.QueueReprintAsync(request.Invoice.Trim(), request.Type);
        return affected > 0 ? Result.Success("Print Command Send") : Result.Fail("Invoice not found");
    }
}
