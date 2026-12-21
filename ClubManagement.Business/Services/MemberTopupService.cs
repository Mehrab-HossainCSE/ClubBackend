using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.Extensions.Options;

namespace ClubManagement.Business.Services;

/// <summary>
/// Member Topup, legacy frmCustomerTopUp:
/// - a card or membership number is padded to 5 digits; several matches are listed to pick from;
/// - an inactive member is refused ("MEMBER IS INACTIVE"); the balance is the master member's (SP_CustomerCurrentBalance);
/// - the ledger row goes to the master member of the membership number ("Master Member Not found" otherwise),
///   with TOPUPID T + 7 digits, Description "TOP UP By :" + card number, no service charge (legacy's box was hidden);
/// - with MemberTopup:WithInvoice the chosen unpaid invoices are marked paid in the same transaction;
/// - the receipt is SP_ReportTopupInvoice; the SMS and e-mail are sent afterwards when configured.
/// </summary>
public class MemberTopupService : IMemberTopupService
{
    /// <summary>Legacy asked a second time above 30000.</summary>
    public const decimal ConfirmAbove = 30000m;

    private const string PayCash = "CASH";
    private const string PayCard = "CARD";
    private const string PayCheque = "CHEQUE";
    private const string PayBankTransfer = "BANK TRANSFER";

    private readonly IMemberTopupRepository _repo;
    private readonly ITopupNotifier _notifier;
    private readonly MemberTopupSettings _settings;
    private readonly TimeProvider _clock;

    public MemberTopupService(IMemberTopupRepository repo, ITopupNotifier notifier, IOptions<MemberTopupSettings> settings, TimeProvider clock)
    {
        _repo = repo;
        _notifier = notifier;
        _settings = settings.Value;
        _clock = clock;
    }

    private DateTime Now => _clock.GetLocalNow().DateTime;

    public async Task<MemberTopupInitDto> GetInitAsync() => new()
    {
        PaymentTypes = await _repo.GetPaymentTypesAsync(),
        Cards = await _repo.GetCardNamesAsync(),
        Banks = await _repo.GetBankNamesAsync(),
        WithInvoice = _settings.WithInvoice,
        ConfirmAbove = ConfirmAbove,
    };

    public async Task<Result<TopupMemberSearchDto>> FindAsync(string? cardOrMembershipNo)
    {
        var no = (cardOrMembershipNo ?? string.Empty).Trim();
        if (no.Length == 0)
            return Result<TopupMemberSearchDto>.Fail("Enter Member Card no");
        if (no.Length > 255)
            return Result<TopupMemberSearchDto>.Fail("Card / membership number can be at most 255 characters.");
        if (no.Length != 5)
            no = no.PadLeft(5, '0');

        var members = await _repo.FindMembersAsync(no, Now);
        return members.Count == 0
            ? Result<TopupMemberSearchDto>.Fail($"No member found with card or membership number {no}.")
            : Result<TopupMemberSearchDto>.Success(new TopupMemberSearchDto { Searched = no, Members = members });
    }

    public async Task<Result<TopupMemberDetailDto>> GetMemberAsync(string? prvCusId)
    {
        if (string.IsNullOrWhiteSpace(prvCusId) || prvCusId.Length > 10)
            return Result<TopupMemberDetailDto>.Fail("Member not found.");
        var (member, photo) = await _repo.GetMemberAsync(prvCusId, Now);
        if (member == null)
            return Result<TopupMemberDetailDto>.Fail("Member not found.");
        if (!member.IsActive)
            return Result<TopupMemberDetailDto>.Fail("MEMBER IS INACTIVE");

        member.Photo = ToDataUrl(photo);
        if (_settings.WithInvoice && member.MembershipNo.Length > 0)
            member.UnpaidInvoices = await _repo.GetUnpaidInvoicesAsync(member.MembershipNo);
        return Result<TopupMemberDetailDto>.Success(member);
    }

    public async Task<Result<TopupReceiptDto>> SaveAsync(SaveMemberTopupRequest request, string userId)
    {
        var payTypes = await _repo.GetPaymentTypesAsync();
        var payType = payTypes.FirstOrDefault(p => string.Equals(p, request.PayType?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (payType == null)
            return Result<TopupReceiptDto>.Fail("Select a payment type.");
        request.PayType = payType;

        // Legacy: CASH keeps neither; BKASH / SSLCOMMERZ keep the transaction number only;
        // CARD picks from the card list, CHEQUE and BANK TRANSFER from the bank list.
        var bank = (request.BankCardName ?? string.Empty).Trim();
        var number = (request.ChequeCardNo ?? string.Empty).Trim();
        switch (payType.ToUpperInvariant())
        {
            case PayCash:
                bank = string.Empty;
                number = string.Empty;
                break;
            case PayCard:
                if (!(await _repo.GetCardNamesAsync()).Contains(bank, StringComparer.OrdinalIgnoreCase))
                    return Result<TopupReceiptDto>.Fail("Select the card.");
                break;
            case PayCheque:
            case PayBankTransfer:
                if (!(await _repo.GetBankNamesAsync()).Contains(bank, StringComparer.OrdinalIgnoreCase))
                    return Result<TopupReceiptDto>.Fail("Select the bank.");
                break;
            default:
                bank = string.Empty;
                break;
        }

        var now = Now;
        var (member, _) = await _repo.GetMemberAsync(request.PrvCusId, now);
        if (member == null)
            return Result<TopupReceiptDto>.Fail("Member not found. Find the member again.");
        if (!member.IsActive)
            return Result<TopupReceiptDto>.Fail("MEMBER IS INACTIVE");

        var masterId = await _repo.GetMasterMemberIdAsync(member.MembershipNo, now);
        if (masterId == null)
            return Result<TopupReceiptDto>.Fail("Master Member Not found");

        var invoices = request.Invoices.Where(i => !string.IsNullOrWhiteSpace(i)).Select(i => i.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (!_settings.WithInvoice)
        {
            invoices.Clear();
        }
        else if (invoices.Count > 0)
        {
            var unpaid = (await _repo.GetUnpaidInvoicesAsync(member.MembershipNo)).Select(u => u.Invoice)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (invoices.Any(i => !unpaid.Contains(i)))
                return Result<TopupReceiptDto>.Fail("An invoice you selected is no longer unpaid. Find the member again.");
        }
        request.Invoices = invoices;
        request.Notes = request.Notes?.Trim();

        var topupId = await _repo.SaveTopupAsync(masterId, "TOP UP By :" + member.CardNo, request, bank, number, userId, now);
        _notifier.Queue(topupId);

        var receipt = await _repo.GetReceiptAsync(topupId) ?? new TopupReceiptDto { TopupId = topupId, Amount = request.Amount };
        var result = Result<TopupReceiptDto>.Success(receipt);
        result.Messages.Add($"Topup {topupId} saved.");
        return result;
    }

    private static string? ToDataUrl(byte[]? bytes)
    {
        if (bytes == null || bytes.Length == 0)
            return null;
        var mime = bytes.Length > 3 && bytes[0] == 0x89 && bytes[1] == 0x50 ? "image/png"
            : bytes.Length > 2 && bytes[0] == 0x47 && bytes[1] == 0x49 ? "image/gif"
            : bytes.Length > 1 && bytes[0] == 0x42 && bytes[1] == 0x4D ? "image/bmp"
            : "image/jpeg";
        return $"data:{mime};base64,{Convert.ToBase64String(bytes)}";
    }
}
