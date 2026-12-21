using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Software Configuration: legacy FrmGlobalSetup (same message on save).
/// The DTO's annotations check lengths, the display-time range and the time format before this runs;
/// this checks them again, so the rules hold for any caller, and adds the happy-hour order.
/// </summary>
public class SoftwareConfigurationService : ISoftwareConfigurationService
{
    /// <summary>Legacy: an empty display time is saved as 1.</summary>
    private const int DefaultDisplayTime = 1;

    private readonly ISoftwareConfigurationRepository _repository;

    public SoftwareConfigurationService(ISoftwareConfigurationRepository repository)
    {
        _repository = repository;
    }

    public async Task<SoftwareConfigurationDto> GetAsync()
    {
        var row = await _repository.GetAsync();
        if (row is null)
        {
            // No row yet: what the legacy form shows on an empty table (times default to midnight here).
            return new SoftwareConfigurationDto
            {
                NowServingDisplayTime = DefaultDisplayTime,
                HappyHourStart = TimeOfDay.Format(null),
                HappyHourEnd = TimeOfDay.Format(null)
            };
        }

        return new SoftwareConfigurationDto
        {
            NowServingDisplayTime = row.NowServingDisplayTime.HasValue ? (int)row.NowServingDisplayTime.Value : null,
            // Legacy radios: "1" is Yes for stock sale, "Y" is Yes for hold; anything else is No.
            AllowWithoutStockSale = row.WithOutStockSale?.Trim() == "1",
            DisableHold = row.DisableHold?.Trim() == "Y",
            HappyHourStart = TimeOfDay.Format(row.HH_Start),
            HappyHourEnd = TimeOfDay.Format(row.HH_End),
            CashCodeId = row.CashCodeId ?? string.Empty,
            CashCodeName = row.CashCodeName ?? string.Empty,
            CreditCardCodeId = row.CreditCardCodeId ?? string.Empty,
            CreditCardCodeName = row.CreditCardCodeName ?? string.Empty,
            UnEarnedRevenueCode = row.UnEarnedRevenueCode ?? string.Empty,
            UnEarnedRevenueName = row.UnEarnedRevenueName ?? string.Empty,
            SalesCodeId = row.SalesCodeId ?? string.Empty,
            SalesCodeName = row.SalesCodeName ?? string.Empty,
            CheuqeCodeId = row.CheuqeCodeId ?? string.Empty,
            CheuqeCodeName = row.CheuqeCodeName ?? string.Empty,
            CouponCodeId = row.CouponCodeId ?? string.Empty,
            CouponCodeTitle = row.CouponCodeTitle ?? string.Empty,
            ContributionCodeId = row.ContributionCodeId ?? string.Empty,
            ContributionCodeName = row.ContributionCodeName ?? string.Empty,
            ComplementaryCode = row.ComplementaryCode ?? string.Empty,
            ComplementaryTitle = row.ComplementaryTitle ?? string.Empty,
            NonRevSalesCode = row.NonRevSalesCode ?? string.Empty,
            NonRevSalesTitle = row.NonRevSalesTitle ?? string.Empty,
            ServiceCode = row.ServiceCode ?? string.Empty,
            ServiceTitle = row.ServiceTitle ?? string.Empty
        };
    }

    public async Task<Result> SaveAsync(SoftwareConfigurationDto request)
    {
        var c = Trimmed(request);

        if (c.NowServingDisplayTime is < 0 or > 999)
        {
            return Result.Fail("Now serving display time must be a whole number of minutes from 0 to 999.");
        }
        if (!TimeOfDay.TryParse(c.HappyHourStart, out var start))
        {
            return Result.Fail("Enter the happy hour start time.");
        }
        if (!TimeOfDay.TryParse(c.HappyHourEnd, out var end))
        {
            return Result.Fail("Enter the happy hour end time.");
        }
        // The Front Office prices happy hour when start <= now <= end on the same day (FrontOfficeRules.InHappyHour),
        // so an end before the start would never apply.
        if (end < start)
        {
            return Result.Fail("Happy hour end must not be earlier than the start. A happy hour cannot run past midnight.");
        }

        var tooLong = TooLong(c);
        if (tooLong is not null)
        {
            return Result.Fail(tooLong);
        }

        c.NowServingDisplayTime ??= DefaultDisplayTime;
        await _repository.SaveAsync(c, start, end);
        return Result.Success("Saved Successfully...");
    }

    private static SoftwareConfigurationDto Trimmed(SoftwareConfigurationDto r) => new()
    {
        NowServingDisplayTime = r.NowServingDisplayTime,
        AllowWithoutStockSale = r.AllowWithoutStockSale,
        DisableHold = r.DisableHold,
        HappyHourStart = r.HappyHourStart?.Trim() ?? string.Empty,
        HappyHourEnd = r.HappyHourEnd?.Trim() ?? string.Empty,
        CashCodeId = T(r.CashCodeId),
        CashCodeName = T(r.CashCodeName),
        CreditCardCodeId = T(r.CreditCardCodeId),
        CreditCardCodeName = T(r.CreditCardCodeName),
        UnEarnedRevenueCode = T(r.UnEarnedRevenueCode),
        UnEarnedRevenueName = T(r.UnEarnedRevenueName),
        SalesCodeId = T(r.SalesCodeId),
        SalesCodeName = T(r.SalesCodeName),
        CheuqeCodeId = T(r.CheuqeCodeId),
        CheuqeCodeName = T(r.CheuqeCodeName),
        CouponCodeId = T(r.CouponCodeId),
        CouponCodeTitle = T(r.CouponCodeTitle),
        ContributionCodeId = T(r.ContributionCodeId),
        ContributionCodeName = T(r.ContributionCodeName),
        ComplementaryCode = T(r.ComplementaryCode),
        ComplementaryTitle = T(r.ComplementaryTitle),
        NonRevSalesCode = T(r.NonRevSalesCode),
        NonRevSalesTitle = T(r.NonRevSalesTitle),
        ServiceCode = T(r.ServiceCode),
        ServiceTitle = T(r.ServiceTitle)
    };

    private static string T(string? value) => value?.Trim() ?? string.Empty;

    /// <summary>The first account code or title longer than its column, as a message; null when all fit.</summary>
    private static string? TooLong(SoftwareConfigurationDto c)
    {
        var fields = new (string Value, int Max, string Label)[]
        {
            (c.CashCodeId, 50, "Cash code id"), (c.CashCodeName, 350, "Cash code title"),
            (c.CreditCardCodeId, 50, "Credit card code id"), (c.CreditCardCodeName, 350, "Credit card code title"),
            (c.UnEarnedRevenueCode, 50, "Unearned revenue code id"), (c.UnEarnedRevenueName, 350, "Unearned revenue code title"),
            (c.SalesCodeId, 50, "Sales code id"), (c.SalesCodeName, 350, "Sales code title"),
            (c.CheuqeCodeId, 50, "Cheque code id"), (c.CheuqeCodeName, 350, "Cheque code title"),
            (c.CouponCodeId, 50, "Coupon code id"), (c.CouponCodeTitle, 350, "Coupon code title"),
            (c.ContributionCodeId, 50, "Contribution code id"), (c.ContributionCodeName, 350, "Contribution code title"),
            (c.ComplementaryCode, 50, "Complementary code id"), (c.ComplementaryTitle, 350, "Complementary code title"),
            (c.NonRevSalesCode, 50, "Non rev. sales code id"), (c.NonRevSalesTitle, 350, "Non rev. sales code title"),
            (c.ServiceCode, 50, "Service code id"), (c.ServiceTitle, 350, "Service code title")
        };
        var bad = fields.FirstOrDefault(f => f.Value.Length > f.Max);
        return bad.Label is null ? null : $"{bad.Label} can be at most {bad.Max} characters.";
    }
}
