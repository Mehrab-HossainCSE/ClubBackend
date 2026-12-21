using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using Microsoft.Extensions.Options;

namespace ClubManagement.Api.Services;

/// <summary>
/// The SOROL accounting API, as legacy frmSorolBookPosting called it:
/// POST v1/account/authenticate {client_id, client_secret} → data.access_token;
/// GET v1/account/CostCenterList and v1/account/CompanyList (bearer) → the first of each;
/// POST v1/account/ApiAccountTrasection with the journals (PascalCase JSON) → Code "200" means accepted.
/// </summary>
public class SorolClient : ISorolClient
{
    public const string HttpClientName = "Sorol";

    // Legacy Newtonsoft defaults: property names as written, case-insensitive reading.
    private static readonly JsonSerializerOptions WriteOptions = new() { PropertyNamingPolicy = null };

    private readonly IHttpClientFactory _httpFactory;
    private readonly SorolSettings _settings;
    private readonly ILogger<SorolClient> _logger;

    public SorolClient(IHttpClientFactory httpFactory, IOptions<SorolSettings> settings, ILogger<SorolClient> logger)
    {
        _httpFactory = httpFactory;
        _settings = settings.Value;
        _logger = logger;
    }

    public bool IsConfigured => Uri.TryCreate(_settings.ApiBaseUrl, UriKind.Absolute, out _);

    private string Url(string path) => _settings.ApiBaseUrl.TrimEnd('/') + "/" + path;

    public async Task<SorolPostOutcome> PostAsync(List<SorolJournal> journals, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
            return new SorolPostOutcome { Status = SorolPostStatus.NotConfigured, Message = "SOROL posting is not set up on the server (Sorol:ApiBaseUrl)." };

        var http = _httpFactory.CreateClient(HttpClientName);
        http.Timeout = TimeSpan.FromSeconds(Math.Max(10, _settings.TimeoutSeconds));

        // 1. Token
        string? token;
        try
        {
            var body = JsonSerializer.Serialize(new { client_id = _settings.ClientId, client_secret = _settings.ClientSecret });
            using var response = await http.PostAsync(Url("v1/account/authenticate"),
                new StringContent(body, Encoding.UTF8, "application/json"), cancellationToken);
            token = null;
            if (response.IsSuccessStatusCode)
            {
                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                if (TryGet(doc.RootElement, "data", out var data) && TryGet(data, "access_token", out var at) && at.ValueKind == JsonValueKind.String)
                    token = at.GetString();
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.LogWarning(ex, "SOROL authentication failed");
            return new SorolPostOutcome { Status = SorolPostStatus.AuthenticationFailed, Message = "Can't reach SOROL: " + ex.Message };
        }
        if (string.IsNullOrEmpty(token))
            return new SorolPostOutcome { Status = SorolPostStatus.AuthenticationFailed };

        // 2. Company and cost centre (legacy took the first of each)
        string costCenter, company;
        try
        {
            costCenter = await FirstAsync(http, token, "v1/account/CostCenterList", "CostCenterShortName", cancellationToken);
            company = await FirstAsync(http, token, "v1/account/CompanyList", "CShortName", cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.LogWarning(ex, "SOROL company / cost centre lookup failed");
            return new SorolPostOutcome { Status = SorolPostStatus.LookupFailed, Message = "Couldn't read the company and cost centre from SOROL: " + ex.Message };
        }
        if (costCenter.Length == 0 || company.Length == 0)
            return new SorolPostOutcome { Status = SorolPostStatus.LookupFailed, Message = "SOROL returned no company or cost centre, so nothing was posted." };

        foreach (var journal in journals)
        {
            journal.CompanyShortCode = company;
            journal.CostCenterID = costCenter;
        }

        // 3. The journals
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, Url("v1/account/ApiAccountTrasection"))
            {
                Content = new StringContent(JsonSerializer.Serialize(journals, WriteOptions), Encoding.UTF8, "application/json"),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await http.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
                return new SorolPostOutcome { Status = SorolPostStatus.HttpError, Code = ((int)response.StatusCode).ToString(), Message = responseBody };

            string code = string.Empty, message = string.Empty;
            try
            {
                using var doc = JsonDocument.Parse(responseBody);
                if (TryGet(doc.RootElement, "Code", out var c))
                    code = c.ValueKind == JsonValueKind.String ? c.GetString() ?? "" : c.GetRawText();
                if (TryGet(doc.RootElement, "Message", out var m) && m.ValueKind == JsonValueKind.String)
                    message = m.GetString() ?? "";
            }
            catch (JsonException)
            {
                message = responseBody;
            }
            return code == "200"
                ? new SorolPostOutcome { Status = SorolPostStatus.Accepted, Code = code, Message = message }
                : new SorolPostOutcome { Status = SorolPostStatus.Rejected, Code = code, Message = message };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(ex, "SOROL journal post failed");
            return new SorolPostOutcome
            {
                Status = SorolPostStatus.Failed,
                Message = "The journals could not be sent to SOROL: " + ex.Message + "\nCheck in SOROL whether they arrived before posting again.",
            };
        }
    }

    private async Task<string> FirstAsync(HttpClient http, string token, string path, string field, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Url(path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            return string.Empty;
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        if (!TryGet(doc.RootElement, "Data", out var data) || data.ValueKind != JsonValueKind.Array || data.GetArrayLength() == 0)
            return string.Empty;
        return TryGet(data[0], field, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : string.Empty;
    }

    private static bool TryGet(JsonElement element, string name, out JsonElement value)
    {
        value = default;
        if (element.ValueKind != JsonValueKind.Object)
            return false;
        foreach (var p in element.EnumerateObject())
        {
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = p.Value;
                return true;
            }
        }
        return false;
    }
}
