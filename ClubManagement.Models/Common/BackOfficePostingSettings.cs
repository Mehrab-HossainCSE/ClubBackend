namespace ClubManagement.Models.Common;

/// <summary>
/// "MemberTopup" section: the settings legacy frmCustomerTopUp read from App.config.
/// </summary>
public class MemberTopupSettings
{
    public const string SectionName = "MemberTopup";

    /// <summary>Legacy isMemberTopupWithInvoice = "Y": the member's unpaid invoices are listed and can be marked paid with the topup.</summary>
    public bool WithInvoice { get; set; }

    /// <summary>
    /// Legacy ApiBaseURL: the communication API that sends the topup SMS and e-mail
    /// (api/Communication/SendLedgerTransactionSMS and .../SendLedgerTransactionMail). Empty: nothing is sent.
    /// </summary>
    public string NotificationApiBaseUrl { get; set; } = string.Empty;
}

/// <summary>
/// "Sorol" section: the SOROL accounting API that Day Close posts journals to (legacy frmSorolBookPosting:
/// SorolApiBaseURL from App.config; client id and secret were written in the code).
/// </summary>
public class SorolSettings
{
    public const string SectionName = "Sorol";

    /// <summary>Base address ending in "/", e.g. https://host/api/. Empty: Day Close can be reviewed but not posted.</summary>
    public string ApiBaseUrl { get; set; } = string.Empty;

    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>Seconds to wait for each SOROL call.</summary>
    public int TimeoutSeconds { get; set; } = 100;
}

/// <summary>"StockReconciliation" section: the password asked for before a reconciliation is saved (legacy wrote it in the code).</summary>
public class StockReconciliationSettings
{
    public const string SectionName = "StockReconciliation";

    /// <summary>Empty: reconciliations cannot be saved.</summary>
    public string AuthorizationPassword { get; set; } = string.Empty;
}
