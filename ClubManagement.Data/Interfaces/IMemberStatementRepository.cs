using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>Rows of the Member Contribution Report and the Email Member Ledger page. Reads only.</summary>
public interface IMemberStatementRepository
{
    Task<List<MemberContributionRow>> GetContributionsAsync(int year, int month);

    /// <summary>Every master member.</summary>
    Task<List<MemberLedgerEmailMember>> GetMembersAsync();

    /// <summary>A master member, or null.</summary>
    Task<MemberStatementMember?> GetMemberAsync(string memberId);

    /// <summary>The member's opening balance and ledger lines of the period, oldest first.</summary>
    Task<MemberLedger> GetLedgerAsync(string memberId, DateTime from, DateTime to);

    /// <summary>The invoices of the member and of the family members who share the membership number.</summary>
    Task<List<MemberInvoiceLine>> GetInvoiceLinesAsync(string memberId, DateTime from, DateTime to);
}
