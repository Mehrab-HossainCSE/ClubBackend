using System.Text;
using System.Text.Json;
using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using Microsoft.Extensions.Options;

namespace ClubManagement.Api.Services;

/// <summary>
/// Legacy frmCustomerTopUp.SendSMSandMail, run after the topup is saved without holding up the page:
/// the SMS and e-mail go through the communication API (MemberTopup:NotificationApiBaseUrl), and each attempt is
/// written to SMSLog as legacy did. Nothing is sent while the address is empty.
/// </summary>
public class TopupNotifier : ITopupNotifier
{
    public const string HttpClientName = "TopupNotification";

    private readonly IServiceScopeFactory _scopes;
    private readonly IHttpClientFactory _httpFactory;
    private readonly MemberTopupSettings _settings;
    private readonly ILogger<TopupNotifier> _logger;

    public TopupNotifier(IServiceScopeFactory scopes, IHttpClientFactory httpFactory, IOptions<MemberTopupSettings> settings, ILogger<TopupNotifier> logger)
    {
        _scopes = scopes;
        _httpFactory = httpFactory;
        _settings = settings.Value;
        _logger = logger;
    }

    public void Queue(string topupId)
    {
        if (!Uri.TryCreate(_settings.NotificationApiBaseUrl, UriKind.Absolute, out _))
            return;
        _ = Task.Run(() => SendAsync(topupId));
    }

    private async Task SendAsync(string topupId)
    {
        using var scope = _scopes.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IMemberTopupRepository>();
        TopupNotificationDto? details = null;
        var smsBody = string.Empty;
        try
        {
            details = await repo.GetNotificationAsync(topupId);
            if (details == null)
                return;

            var http = _httpFactory.CreateClient(HttpClientName);
            http.Timeout = TimeSpan.FromSeconds(60);
            var baseUrl = _settings.NotificationApiBaseUrl.TrimEnd('/') + "/";

            smsBody = "D/CCCL Member, Tk." + details.Amount.ToString("N2") + " has been added to your A/C, inv no." + details.TopupId +
                      ". Current Balance is Tk. " + details.CurrentBalance.ToString("N2") + ". Thanks";

            if (!string.IsNullOrEmpty(details.Phone))
            {
                var json = JsonSerializer.Serialize(new { PhoneNumber = details.Phone, Message = smsBody });
                using var response = await http.PostAsync(baseUrl + "api/Communication/SendLedgerTransactionSMS",
                    new StringContent(json, Encoding.UTF8, "application/json"));
                var (success, status) = ReadResult(await response.Content.ReadAsStringAsync());
                await repo.InsertSmsLogAsync(details, topupId, smsBody, success, status, "SMS");
            }
            else
            {
                await repo.InsertSmsLogAsync(details, topupId, smsBody, "False", "Phone Number is Empty", "SMS");
            }

            if (!string.IsNullOrEmpty(details.Email))
            {
                using var content = new MultipartFormDataContent
                {
                    { new StringContent(details.Email), "To" },
                    { new StringContent("CCCL Transaction Alert"), "Subject" },
                    { new StringContent(EmailBody(details)), "Body" },
                };
                using var response = await http.PostAsync(baseUrl + "api/Communication/SendLedgerTransactionMail", content);
                var (success, status) = ReadResult(await response.Content.ReadAsStringAsync());
                // Legacy logged the SMS text as the e-mail's message body too.
                await repo.InsertSmsLogAsync(details, topupId, smsBody, success, status, "Email");
            }
            else
            {
                await repo.InsertSmsLogAsync(details, topupId, smsBody, "False", "Email Address is Empty", "Email");
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Topup {TopupId}: SMS / e-mail failed", topupId);
            try
            {
                await repo.InsertSmsLogAsync(details, topupId, smsBody, "Exception", ex.Message, "Error");
            }
            catch (Exception logEx)
            {
                _logger.LogWarning(logEx, "Topup {TopupId}: SMSLog write failed", topupId);
            }
        }
    }

    // Legacy APIResultSMS { Success, StatusMessage }: logged as ResponseStatus and ResponseMessage.
    private static (string Success, string StatusMessage) ReadResult(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            string success = "False", message = string.Empty;
            foreach (var p in doc.RootElement.EnumerateObject())
            {
                if (p.Name.Equals("Success", StringComparison.OrdinalIgnoreCase))
                    success = p.Value.ValueKind == JsonValueKind.True ? "True" : "False";
                else if (p.Name.Equals("StatusMessage", StringComparison.OrdinalIgnoreCase))
                    message = p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString() ?? "" : p.Value.GetRawText();
            }
            return (success, message);
        }
        catch (JsonException)
        {
            return ("False", body.Length > 1000 ? body[..1000] : body);
        }
    }

    private static string EmailBody(TopupNotificationDto d) => @"<!DOCTYPE html>
<html lang='en'>
<head>
    <meta charset='UTF-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <style>
        body { font-family: Arial, sans-serif; background-color: #f8f8f8; color: #333; margin: 0; padding: 0; }
        .container { width: 100%; max-width: 600px; margin: 0 auto; padding: 20px; background-color: #ffffff; border-radius: 8px; box-shadow: 0 2px 4px rgba(0, 0, 0, 0.1); }
        .header { text-align: center; padding: 10px 0; background-color: #007bff; color: #fff; border-top-left-radius: 8px; border-top-right-radius: 8px; }
        .content { padding: 20px; }
        .content h2 { color: #007bff; }
        .transaction-details { margin: 20px 0; font-size: 14px; line-height: 1.5; }
        .transaction-details .label { font-weight: bold; color: #555; }
        .footer { margin-top: 30px; text-align: center; font-size: 12px; color: #777; border-top: 1px solid #eaeaea; padding-top: 15px; }
    </style>
</head>
<body>
    <div class='container'>
        <div class='header'>
            <h1>Thank You for Your TOPUP, CCCL Member!</h1>
        </div>
        <div class='content'>
            <h2>Transaction Invoice</h2>
            <p>Dear CCCL Member #<strong>" + System.Net.WebUtility.HtmlEncode(d.MembershipNo) + @"</strong>,</p>
            <p>Thank you for your recent TOPUP! Here are the details of your TOPUP:</p>
            <div class='transaction-details'>
                <p><span class='label'>Amount:</span> BDT " + d.Amount + @"</p>
                <p><span class='label'>TOPUP ID:</span> " + d.TopupId + @"</p>
                <p><span class='label'>Date:</span> " + d.TopUpDate.ToShortDateString() + @"</p>
                <p><span class='label'>Current Balance:</span> BDT " + d.CurrentBalance + @"</p>
            </div>
            <p style='color: red;'>This is a system-generated email. Please do not reply.</p>
            <p>If you have any questions or concerns about this transaction, please feel free to contact us.</p>
        </div>
        <div class='footer'>
            <p>Best regards,</p>
            <p>CCCL Team</p>
        </div>
    </div>
</body>
</html>";
}
