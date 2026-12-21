using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>Member Topup (legacy frmCustomerTopUp, CustomerRepositories, SaleRepositories.GetUnpaidInvoiceList).</summary>
public interface IMemberTopupRepository
{
    Task<List<string>> GetPaymentTypesAsync();
    Task<List<string>> GetCardNamesAsync();
    Task<List<string>> GetBankNamesAsync();

    /// <summary>Members whose CardNo or MembershipNO is <paramref name="cardOrMembershipNo"/> and who have not expired.</summary>
    Task<List<TopupMemberMatchDto>> FindMembersAsync(string cardOrMembershipNo, DateTime today);

    /// <summary>The member (not expired) with the master member's balance and the photo bytes.</summary>
    Task<(TopupMemberDetailDto? Member, byte[]? Photo)> GetMemberAsync(string prvCusId, DateTime today);

    Task<List<TopupUnpaidInvoiceDto>> GetUnpaidInvoicesAsync(string membershipNo);

    /// <summary>The master member (IsMasterMember = 1, not expired) of a membership number, or null.</summary>
    Task<string?> GetMasterMemberIdAsync(string membershipNo, DateTime today);

    /// <summary>Writes the ledger row and marks the invoices paid in one transaction; returns the new TOPUPID.</summary>
    Task<string> SaveTopupAsync(string masterId, string description, SaveMemberTopupRequest request,
        string bankCardName, string chequeCardNo, string userId, DateTime now);

    Task<TopupReceiptDto?> GetReceiptAsync(string topupId);

    Task<TopupNotificationDto?> GetNotificationAsync(string topupId);

    Task InsertSmsLogAsync(TopupNotificationDto? details, string topupId, string messageBody,
        string responseStatus, string responseMessage, string transactionType);
}
