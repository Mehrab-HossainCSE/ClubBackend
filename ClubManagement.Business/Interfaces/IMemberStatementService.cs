using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

/// <summary>Reports > Member Contribution Report and Email Member Ledger.</summary>
public interface IMemberStatementService
{
    Task<Result<SalesReportPage>> GetContributionAsync(MemberContributionRequest request, string generatedBy);

    Task<MemberLedgerEmailLookups> GetLookupsAsync();
    Task<Result<MemberLedgerRecipient>> GetRecipientAsync(string memberId);

    /// <summary>The report as the member would receive it (legacy "Preview").</summary>
    Task<Result<SalesReportPage>> GetLedgerAsync(MemberLedgerEmailRequest request, string generatedBy);

    /// <summary>Mails the report to the member as a PDF.</summary>
    Task<Result> SendLedgerAsync(SendMemberLedgerRequest request, CancellationToken cancellationToken);
}

/// <summary>Makes the PDF of a report: the company heading, the filters, and every line of the page given.</summary>
public interface IReportPdfWriter
{
    byte[] Write(SalesReportPage report, IReadOnlyList<(string Label, string Value)> filters);
}

public class MailToSend
{
    public required IReadOnlyList<string> To { get; init; }

    /// <summary>Used when the settings name no sender.</summary>
    public required string FromName { get; init; }
    public required string Subject { get; init; }
    public required string HtmlBody { get; init; }
    public required string AttachmentName { get; init; }
    public required byte[] Attachment { get; init; }
}

/// <summary>Sends mail through the account in the "Email" settings.</summary>
public interface IMailSender
{
    bool IsConfigured { get; }

    /// <summary>Null when the mail server accepted the mail, otherwise what went wrong.</summary>
    Task<string?> SendAsync(MailToSend mail, CancellationToken cancellationToken);
}
