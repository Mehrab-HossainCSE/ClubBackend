namespace ClubManagement.Models.Common;

/// <summary>
/// "Email" section: the mail account that sends member statements (legacy EmailHelper: smtp.gmail.com, port 587, SSL,
/// with EmailUser / EmailPass from App.config). Keep the password in user secrets or an environment variable
/// (Email__Password). While Host or the sender is empty nothing is sent.
/// </summary>
public class EmailSettings
{
    public const string SectionName = "Email";

    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    /// <summary>Sender address; empty = UserName.</summary>
    public string FromAddress { get; set; } = string.Empty;

    /// <summary>Sender name; empty = the company name of Company Setup.</summary>
    public string FromName { get; set; } = string.Empty;

    /// <summary>
    /// When set, every mail goes to this address instead of the member (legacy did this while debugging).
    /// For trying it out; empty in production.
    /// </summary>
    public string TestRecipient { get; set; } = string.Empty;

    public int TimeoutSeconds { get; set; } = 60;
}
