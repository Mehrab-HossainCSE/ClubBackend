using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

/// <summary>Member Topup (legacy frmCustomerTopUp): Back Office menu M003 and the dashboard's Topup tile.</summary>
public interface IMemberTopupService
{
    Task<MemberTopupInitDto> GetInitAsync();
    Task<Result<TopupMemberSearchDto>> FindAsync(string? cardOrMembershipNo);
    Task<Result<TopupMemberDetailDto>> GetMemberAsync(string? prvCusId);
    Task<Result<TopupReceiptDto>> SaveAsync(SaveMemberTopupRequest request, string userId);
}

/// <summary>Sends the topup SMS and e-mail after the topup is saved (legacy SendSMSandMail), without delaying the save.</summary>
public interface ITopupNotifier
{
    void Queue(string topupId);
}

/// <summary>Day Close &amp; Account Posting (legacy frmSorolBookPosting): menu M009 and the dashboard's Day Close tile.</summary>
public interface IDayCloseService
{
    Task<Result<DayCloseLoadDto>> LoadAsync(DateTime? date);
    Task<Result> PostAsync(DateTime? date, string userId);
}

public enum SorolPostStatus
{
    NotConfigured,
    AuthenticationFailed,
    LookupFailed,
    Accepted,
    Rejected,
    HttpError,
    Failed,
}

/// <summary>What happened to a SOROL posting.</summary>
public class SorolPostOutcome
{
    public SorolPostStatus Status { get; init; }
    /// <summary>The API's code (Rejected) or the HTTP status (HttpError).</summary>
    public string Code { get; init; } = string.Empty;
    /// <summary>The API's message, the response body, or the error.</summary>
    public string Message { get; init; } = string.Empty;
}

/// <summary>
/// The SOROL accounting API (legacy frmSorolBookPosting AuthenticateAsync, getCostCenterInfo, getCompanyInfo and the
/// ApiAccountTrasection post). Fills each journal's CompanyShortCode and CostCenterID from the API's first company and
/// first cost centre, as legacy, then posts them all in one request.
/// </summary>
public interface ISorolClient
{
    bool IsConfigured { get; }
    Task<SorolPostOutcome> PostAsync(List<SorolJournal> journals, CancellationToken cancellationToken = default);
}
