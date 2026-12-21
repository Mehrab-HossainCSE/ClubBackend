using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.Common;
using Microsoft.Extensions.Options;

namespace ClubManagement.Api.Services;

/// <summary>
/// Legacy EmailHelper.EmailSenderWithAttachment. Legacy hid every failure and still said "Mail send successfully";
/// here the reason comes back. Addresses are not written to the log.
/// </summary>
public class SmtpMailSender : IMailSender
{
    private readonly EmailSettings _settings;
    private readonly ILogger<SmtpMailSender> _logger;

    public SmtpMailSender(IOptions<EmailSettings> settings, ILogger<SmtpMailSender> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    private string Sender => string.IsNullOrWhiteSpace(_settings.FromAddress) ? _settings.UserName : _settings.FromAddress;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_settings.Host) && MailAddress.TryCreate(Sender, out _);

    public async Task<string?> SendAsync(MailToSend mail, CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            return "E-mail is not set up on the server.";
        }

        using var message = new MailMessage
        {
            From = new MailAddress(Sender, string.IsNullOrWhiteSpace(_settings.FromName) ? mail.FromName : _settings.FromName, Encoding.UTF8),
            Subject = mail.Subject,
            SubjectEncoding = Encoding.UTF8,
            Body = mail.HtmlBody,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = true
        };
        IEnumerable<string> recipients = string.IsNullOrWhiteSpace(_settings.TestRecipient) ? mail.To : new[] { _settings.TestRecipient.Trim() };
        foreach (var address in recipients)
        {
            message.To.Add(new MailAddress(address));
        }
        message.Attachments.Add(new Attachment(new MemoryStream(mail.Attachment), mail.AttachmentName, MediaTypeNames.Application.Pdf));

        using var smtp = new SmtpClient(_settings.Host, _settings.Port) { EnableSsl = _settings.EnableSsl };
        if (!string.IsNullOrEmpty(_settings.UserName))
        {
            smtp.Credentials = new NetworkCredential(_settings.UserName, _settings.Password);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_settings.TimeoutSeconds, 10, 300)));
        try
        {
            await smtp.SendMailAsync(message, timeout.Token);
            return null;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Member statement: the mail server did not answer in time.");
            return "The mail server did not answer in time. The mail may not have been sent.";
        }
        catch (SmtpFailedRecipientException ex)
        {
            _logger.LogWarning("Member statement: the mail server refused a recipient ({Status}).", ex.StatusCode);
            // With several addresses the mail still goes to the accepted ones.
            var refused = (ex is SmtpFailedRecipientsException several ? several.InnerExceptions : new[] { ex })
                .Select(e => e.FailedRecipient?.Trim('<', '>')).Where(a => !string.IsNullOrEmpty(a)).ToList();
            return refused.Count > 0 && refused.Count < message.To.Count
                ? $"The mail was sent, but the mail server did not accept {string.Join(", ", refused)}."
                : "The mail server did not accept the member's e-mail address.";
        }
        catch (SmtpException ex)
        {
            _logger.LogWarning(ex, "Member statement: the mail could not be sent ({Status}).", ex.StatusCode);
            return "The mail could not be sent. Check the mail account in the API settings and try again.";
        }
    }
}
