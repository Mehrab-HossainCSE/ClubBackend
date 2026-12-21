using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>Checks more than one Back Office setup page applies.</summary>
internal static class SetupRules
{
    /// <summary>
    /// A percentage kept in a money column: 0 to 100, at most 4 decimals. Empty counts as 0
    /// (legacy sent empty text, which SQL Server turns into 0). Returns the message to show, or null when valid.
    /// </summary>
    public static string? CheckPercent(decimal? value, string label, out decimal percent)
    {
        percent = value ?? 0m;
        if (percent < 0 || percent > 100)
            return $"{label} must be from 0 to 100.";
        if (decimal.Round(percent, 4) != percent)
            return $"{label} can have at most 4 decimal places.";
        return null;
    }

    /// <summary>The trimmed text, or a message when it is longer than the column; null text counts as empty.</summary>
    public static string? CheckLength(string? value, int max, string label, out string text)
    {
        text = value?.Trim() ?? string.Empty;
        return text.Length > max ? $"{label} can be at most {max} characters." : null;
    }

    /// <summary>The signed-in user's id cut to an audit column's size (CreateBy, UpdatedBy...).</summary>
    public static string FitUser(string userId, int max) => userId.Length > max ? userId[..max] : userId;

    /// <summary>"3 suppliers, 1 purchase orders" for a delete refused while the record is in use.</summary>
    public static string UsageText(IEnumerable<UsageCount> usage) => string.Join(", ", usage.Select(u => $"{u.Count} {u.Label}"));

    /// <summary>A successful save carrying the saved record and the message to show.</summary>
    public static Result<T> Saved<T>(T data, string message)
    {
        var result = Result<T>.Success(data);
        result.Messages.Add(message);
        return result;
    }
}
