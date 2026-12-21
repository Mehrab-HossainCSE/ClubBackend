using System.Globalization;
using System.Net;
using System.Net.Mail;
using System.Text.RegularExpressions;
using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;
using static ClubManagement.Models.BackOffice.SalesReportColumnKind;

namespace ClubManagement.Business.Services;

/// <summary>
/// Reports > Member Contribution Report (legacy frmMemberContributionReport, R022) and Email Member Ledger
/// (legacy frmMemberLedgerReportEmail, R023). Columns, groups and totals are those of the Crystal reports
/// CRMemberContribution, CRMemberLedger and CRMemberSalesInvoiceDetails.
/// </summary>
public partial class MemberStatementService : IMemberStatementService
{
    /// <summary>A longer statement is not made into a PDF: it would be too big to mail.</summary>
    private const int MaxMailRows = 5_000;

    private const string NoData = "No data found for this period.";

    /// <summary>Legacy text under every statement mail (its links had no https:// and opened nothing).</summary>
    private const string MailFooter =
        "<br><br><br><br>Software By MEDIASOFT. <a href=\"https://www.mediasoftbd.com\">Web: www.mediasoftbd.com</a>, " +
        "<a href=\"https://www.facebook.com/mediasoftbd\">fb: www.facebook.com/mediasoftbd</a>";

    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    private readonly IMemberStatementRepository _statements;
    private readonly IReportHeaderService _header;
    private readonly ISalesReportCache _cache;
    private readonly IReportPdfWriter _pdf;
    private readonly IMailSender _mail;
    private readonly TimeProvider _clock;

    public MemberStatementService(IMemberStatementRepository statements, IReportHeaderService header, ISalesReportCache cache,
        IReportPdfWriter pdf, IMailSender mail, TimeProvider clock)
    {
        _statements = statements;
        _header = header;
        _cache = cache;
        _pdf = pdf;
        _mail = mail;
        _clock = clock;
    }

    private DateTime Now => _clock.GetLocalNow().DateTime;

    // ---------- Member Contribution Report ----------

    public Task<Result<SalesReportPage>> GetContributionAsync(MemberContributionRequest request, string generatedBy) =>
        PageAsync($"MemberContribution|{request.Year}|{request.Month}", request.Refresh,
            () => BuildContributionAsync(request.Year, request.Month), request.Page, request.PageSize, request.AllPages, generatedBy);

    // CRMemberContribution; the procedure has no order, so the web lists the members by membership number.
    private async Task<SalesReportTable> BuildContributionAsync(int year, int month)
    {
        var rows = (await _statements.GetContributionsAsync(year, month))
            .OrderBy(r => r.MembershipNO, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.CusName, StringComparer.OrdinalIgnoreCase);
        return new SalesReportTable<MemberContributionRow>(rows, new SalesReportField<MemberContributionRow>[]
        {
            new("Membership No", Text, r => r.MembershipNO),
            new("Card No", Text, r => r.CardNo),
            new("Member Name", Text, r => r.CusName),
            new("Adult Member", Number, r => r.AdultMemberCount, r => r.AdultMemberCount),
            new("Child Member", Number, r => r.ChildMemberCount, r => r.ChildMemberCount),
            new("Contribution", Money, r => r.CommisionAmount, r => r.CommisionAmount)
        })
        { Title = "Member Contribution Report", GeneratedAt = Now };
    }

    // ---------- Email Member Ledger ----------

    public async Task<MemberLedgerEmailLookups> GetLookupsAsync() => new()
    {
        Members = await _statements.GetMembersAsync(),
        IsEmailReady = _mail.IsConfigured
    };

    public async Task<Result<MemberLedgerRecipient>> GetRecipientAsync(string memberId)
    {
        var member = await FindMemberAsync(memberId);
        if (member is null)
        {
            return Result<MemberLedgerRecipient>.Fail("Choose a member.");
        }
        var (addresses, problem) = Addresses(member);
        return Result<MemberLedgerRecipient>.Success(new MemberLedgerRecipient { Email = string.Join(", ", addresses), Problem = problem });
    }

    public async Task<Result<SalesReportPage>> GetLedgerAsync(MemberLedgerEmailRequest request, string generatedBy)
    {
        var error = Check(request.Type, request.FromDate, request.ToDate);
        var member = error is null ? await FindMemberAsync(request.MemberId) : null;
        if (member is null)
        {
            return Result<SalesReportPage>.Fail(error ?? "Choose a member.");
        }
        return await LedgerPageAsync(member, request.Type!, request.FromDate!.Value.Date, request.ToDate!.Value.Date, request.Refresh,
            request.Page, request.PageSize, request.AllPages, generatedBy);
    }

    public async Task<Result> SendLedgerAsync(SendMemberLedgerRequest request, CancellationToken cancellationToken)
    {
        if (!_mail.IsConfigured)
        {
            return Result.Fail("E-mail is not set up on the server. Fill in the Email section of the API settings.");
        }
        var error = Check(request.Type, request.FromDate, request.ToDate);
        if (error is null && string.IsNullOrWhiteSpace(request.Subject))
        {
            error = "Enter the subject.";
        }
        if (error is null && string.IsNullOrWhiteSpace(request.Body))
        {
            error = "Enter the message.";
        }
        var member = error is null ? await FindMemberAsync(request.MemberId) : null;
        if (member is null)
        {
            return Result.Fail(error ?? "Choose a member.");
        }
        var (addresses, problem) = Addresses(member);
        if (problem.Length > 0)
        {
            return Result.Fail(problem);
        }

        // Read again, as legacy: the member gets the balance of this moment, not of an earlier preview.
        var from = request.FromDate!.Value.Date;
        var to = request.ToDate!.Value.Date;
        var result = await LedgerPageAsync(member, request.Type!, from, to, refresh: true, 1, 0, allPages: true, string.Empty);
        if (result.Data is not { } page)
        {
            return Result.Fail(result.Messages.FirstOrDefault() ?? NoData);
        }
        if (page.TotalRows == 0)
        {
            return Result.Fail(NoData);
        }
        if (page.TotalRows > MaxMailRows)
        {
            return Result.Fail($"This report has {page.TotalRows:N0} rows, too many to e-mail. Choose a shorter period.");
        }

        var company = page.Company.CompanyName.Trim();
        var sendingProblem = await _mail.SendAsync(new MailToSend
        {
            To = addresses,
            FromName = company,
            Subject = LineBreaks().Replace(request.Subject.Trim(), " "),
            HtmlBody = LineBreaks().Replace(WebUtility.HtmlEncode(request.Body.Trim()), "<br>") + MailFooter,
            // Legacy: "Statement from Netherlands Recreation Centre.pdf", the name of another club.
            AttachmentName = FileName(company.Length > 0 ? $"Statement from {company}" : "Statement") + ".pdf",
            Attachment = _pdf.Write(page, new[] { ("Period", from == to ? Day(from) : $"{Day(from)} to {Day(to)}") })
        }, cancellationToken);

        return sendingProblem is null ? Result.Success($"Mail sent to {string.Join(", ", addresses)}.") : Result.Fail(sendingProblem);
    }

    private Task<Result<SalesReportPage>> LedgerPageAsync(MemberStatementMember member, string type, DateTime from, DateTime to, bool refresh,
        int number, int pageSize, bool allPages, string generatedBy) =>
        PageAsync($"MemberLedgerEmail|{type}|{from:yyyyMMdd}|{to:yyyyMMdd}|{member.PrvCusID}", refresh,
            () => type == MemberLedgerEmailType.Details ? BuildDetailsAsync(member, from, to) : BuildSummaryAsync(member, from, to),
            number, pageSize, allPages, generatedBy);

    // CRMemberLedger: an opening line, the period's lines with the running balance, and the closing balance.
    private async Task<SalesReportTable> BuildSummaryAsync(MemberStatementMember member, DateTime from, DateTime to)
    {
        var ledger = await _statements.GetLedgerAsync(member.PrvCusID, from, to);
        var rows = new List<MemberLedgerEntry>(ledger.Entries.Count + 1);
        if (ledger.Entries.Count > 0) // legacy shows nothing for a member without transactions in the period
        {
            var balance = ledger.Opening;
            rows.Add(new MemberLedgerEntry { Dates = from.AddDays(-1), Description = "Opening Balance", Balance = balance, ClosingPart = balance });
            foreach (var entry in ledger.Entries)
            {
                balance += entry.Amount;
                entry.Balance = balance;
                entry.ClosingPart = entry.Amount;
                rows.Add(entry);
            }
        }
        return new SalesReportTable<MemberLedgerEntry>(rows,
            new SalesReportField<MemberLedgerEntry>[]
            {
                new("Date", Date, r => r.Dates),
                new("Description", Text, r => r.Description),
                new("Notes", Text, r => r.Notes),
                new("Pay Type", Text, r => r.PayType),
                new("Bank / Card", Text, r => r.BankCreditCardName),
                new("Amount", Money, r => r.Amount),
                new("Balance", Money, r => r.Balance, r => r.ClosingPart)
            },
            new[]
            {
                new SalesReportGroup<MemberLedgerEntry>(_ => member.PrvCusID,
                    _ => MemberHeading(member.CusName, member.CardNo, member.MembershipNO, member.Phone), _ => "Closing Balance")
            })
        { Title = "Member Ledger Report", GeneratedAt = Now, HasGrandTotal = false }; // one member: it would repeat the closing balance
    }

    // CRMemberSalesInvoiceDetails: member, then invoice (by its last 7 digits), then the lines as sold.
    private async Task<SalesReportTable> BuildDetailsAsync(MemberStatementMember member, DateTime from, DateTime to)
    {
        var rows = await _statements.GetInvoiceLinesAsync(member.PrvCusID, from, to);
        return new SalesReportTable<MemberInvoiceLine>(rows,
            new SalesReportField<MemberInvoiceLine>[]
            {
                new("Item", Text, r => r.ItemName),
                new("RPU", Money, r => r.RPU),
                new("Qty", Quantity, r => r.SQty2, r => r.SQty2),
                new("Disc Amt", Money, r => r.DiscAmt),
                new("Serv. Charge", Money, r => r.SrvChrg),
                new("Net Amount", Money, r => r.TotalAmount, r => r.TotalAmount)
            },
            new[]
            {
                new SalesReportGroup<MemberInvoiceLine>(r => r.PrvCustId,
                    r => MemberHeading(r.CustomerName, r.CardNo, r.MembershipNo, string.Empty), _ => "Member Total"),
                new SalesReportGroup<MemberInvoiceLine>(InvoiceKey,
                    r => $"Invoice No # {(r.Invoice.Length > 0 ? r.Invoice : "-")}, Date: {(r.SaleDT is { } day ? Day(day) : "-")}", _ => "Invoice Total")
            })
        { Title = "Member Sales Details Report", GeneratedAt = Now };
    }

    // ---------- Shared ----------

    private Task<Result<SalesReportPage>> PageAsync(string key, bool refresh, Func<Task<SalesReportTable>> build, int number, int pageSize,
        bool allPages, string generatedBy) =>
        _cache.PageAsync(_header, key, refresh, build, number, pageSize, allPages, generatedBy);

    private async Task<MemberStatementMember?> FindMemberAsync(string? memberId) =>
        string.IsNullOrWhiteSpace(memberId) || memberId.Trim().Length > 20 ? null : await _statements.GetMemberAsync(memberId.Trim());

    private static string? Check(string? type, DateTime? from, DateTime? to)
    {
        if (type is not (MemberLedgerEmailType.Summary or MemberLedgerEmailType.Details))
        {
            return "Choose the report type.";
        }
        if (from is null)
        {
            return "Choose the start date.";
        }
        if (to is null)
        {
            return "Choose the end date.";
        }
        if (from.Value.Year < 1900 || to.Value.Year > 2100)
        {
            return "Choose a valid period.";
        }
        return from.Value.Date > to.Value.Date ? "Start date can't be later than end date." : null;
    }

    /// <summary>
    /// The member's valid addresses. Some members have two in one field, separated by a comma, semicolon or space.
    /// Legacy mails only members whose Active is Yes.
    /// </summary>
    private static (IReadOnlyList<string> Addresses, string Problem) Addresses(MemberStatementMember member)
    {
        if (!member.Active.Trim().Equals("YES", StringComparison.OrdinalIgnoreCase))
        {
            return (Array.Empty<string>(), "This member is not active, so nothing can be sent.");
        }
        var addresses = member.Email.Split(new[] { ',', ';', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(a => EmailPattern().IsMatch(a) && MailAddress.TryCreate(a, out _))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (addresses.Count > 0)
        {
            return (addresses, string.Empty);
        }
        return (addresses, member.Email.Trim().Length == 0 ? "This member has no e-mail address." : "This member's e-mail address is not valid.");
    }

    private static string MemberHeading(string name, string cardNo, string membershipNo, string phone)
    {
        var parts = new[] { ("Name", name), ("Phone", phone), ("Card", cardNo), ("Membership", membershipNo) };
        return string.Join(", ", parts.Where(p => p.Item2.Trim().Length > 0).Select(p => $"{p.Item1}: {p.Item2.Trim()}"));
    }

    /// <summary>Legacy InvoiceNumeric = RIGHT(Invoice, 7); the whole number after it keeps two invoices apart.</summary>
    private static string InvoiceKey(MemberInvoiceLine line) =>
        (line.Invoice.Length > 7 ? line.Invoice[^7..] : line.Invoice).PadLeft(7, '0') + "|" + line.Invoice;

    private static string Day(DateTime day) => day.ToString("dd MMM yyyy", Invariant);

    private static string FileName(string name) => NotInFileNames().Replace(name, " ").Trim();

    [GeneratedRegex(@"^[^@\s<>""]+@[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)+$")]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"\r\n|\r|\n")]
    private static partial Regex LineBreaks();

    [GeneratedRegex(@"[\\/:*?""<>|\p{C}]+")]
    private static partial Regex NotInFileNames();
}
