using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>Legacy FrmGlobalSetup: SoftwareConfiguration holds one row, with no key.</summary>
public class SoftwareConfigurationRepository : ISoftwareConfigurationRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public SoftwareConfigurationRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // FrmGlobalSetup.GetSoftwareConfiguration: the visible columns of the first row.
    public async Task<SoftwareConfigurationRow?> GetAsync()
    {
        const string sql = @"
SELECT TOP 1 NowServingDisplayTime, WithOutStockSale, DisableHold, HH_Start, HH_End,
       CashCodeId, CashCodeName, CreditCardCodeId, CreditCardCodeName, UnEarnedRevenueCode, UnEarnedRevenueName,
       SalesCodeId, SalesCodeName, CheuqeCodeId, CheuqeCodeName, CouponCodeId, CouponCodeTitle,
       ContributionCodeId, ContributionCodeName, ComplementaryCode, ComplementaryTitle,
       NonRevSalesCode, NonRevSalesTitle, ServiceCode, ServiceTitle
FROM   dbo.SoftwareConfiguration";
        using var db = _connectionFactory.CreateConnection();
        return await db.QueryFirstOrDefaultAsync<SoftwareConfigurationRow>(sql);
    }

    /// <summary>
    /// FrmGlobalSetup.SaveModifierConfiguration: updates every row (no WHERE, as legacy), else inserts.
    /// Only the columns the form shows are written; the hidden ones keep their values, as they do when the
    /// legacy form writes back what it loaded. Happy-hour times keep the stored date and take the new time,
    /// as the legacy time picker does. A new row gets the hidden columns the legacy insert gives them.
    /// </summary>
    public async Task SaveAsync(SoftwareConfigurationDto c, TimeSpan happyHourStart, TimeSpan happyHourEnd)
    {
        const string sql = @"
DECLARE @Today datetime = DATEADD(day, DATEDIFF(day, 0, GETDATE()), 0);
IF EXISTS (SELECT 1 FROM dbo.SoftwareConfiguration)
    UPDATE dbo.SoftwareConfiguration
    SET    NowServingDisplayTime = @NowServingDisplayTime,
           WithOutStockSale = @WithOutStockSale,
           DisableHold = @DisableHold,
           HH_Start = DATEADD(day, DATEDIFF(day, 0, ISNULL(HH_Start, @Today)), CAST(@HhStart AS datetime)),
           HH_End   = DATEADD(day, DATEDIFF(day, 0, ISNULL(HH_End,   @Today)), CAST(@HhEnd   AS datetime)),
           CashCodeId = @CashCodeId, CashCodeName = @CashCodeName,
           CreditCardCodeId = @CreditCardCodeId, CreditCardCodeName = @CreditCardCodeName,
           UnEarnedRevenueCode = @UnEarnedRevenueCode, UnEarnedRevenueName = @UnEarnedRevenueName,
           SalesCodeId = @SalesCodeId, SalesCodeName = @SalesCodeName,
           CheuqeCodeId = @CheuqeCodeId, CheuqeCodeName = @CheuqeCodeName,
           CouponCodeId = @CouponCodeId, CouponCodeTitle = @CouponCodeTitle,
           ContributionCodeId = @ContributionCodeId, ContributionCodeName = @ContributionCodeName,
           ComplementaryCode = @ComplementaryCode, ComplementaryTitle = @ComplementaryTitle,
           NonRevSalesCode = @NonRevSalesCode, NonRevSalesTitle = @NonRevSalesTitle,
           ServiceCode = @ServiceCode, ServiceTitle = @ServiceTitle;
ELSE
    INSERT INTO dbo.SoftwareConfiguration
           (ItemwiseModifier, CategoryWiseServiceCharge, NowServingDisplayTime, WithOutStockSale, DisableHold,
            ItemWisePrinter, KotForHoldItemDelete, DraftInvoiceConfirmation, CookingInstruction, IsHHEnable, HH_Start, HH_End,
            CashCodeId, CashCodeName, CreditCardCodeId, CreditCardCodeName, UnEarnedRevenueCode, UnEarnedRevenueName,
            SalesCodeId, SalesCodeName, CheuqeCodeId, CheuqeCodeName, CouponCodeId, CouponCodeTitle,
            ContributionCodeId, ContributionCodeName, ComplementaryCode, ComplementaryTitle,
            NonRevSalesCode, NonRevSalesTitle, ServiceCode, ServiceTitle)
    VALUES ('1', '0', @NowServingDisplayTime, @WithOutStockSale, @DisableHold,
            'N', 'N', 'N', 'N', 'N', @Today + CAST(@HhStart AS datetime), @Today + CAST(@HhEnd AS datetime),
            @CashCodeId, @CashCodeName, @CreditCardCodeId, @CreditCardCodeName, @UnEarnedRevenueCode, @UnEarnedRevenueName,
            @SalesCodeId, @SalesCodeName, @CheuqeCodeId, @CheuqeCodeName, @CouponCodeId, @CouponCodeTitle,
            @ContributionCodeId, @ContributionCodeName, @ComplementaryCode, @ComplementaryTitle,
            @NonRevSalesCode, @NonRevSalesTitle, @ServiceCode, @ServiceTitle);";

        using var db = _connectionFactory.CreateConnection();
        await db.ExecuteAsync(sql, new
        {
            c.NowServingDisplayTime,
            WithOutStockSale = c.AllowWithoutStockSale ? "1" : "0",
            DisableHold = c.DisableHold ? "Y" : "N",
            HhStart = happyHourStart,
            HhEnd = happyHourEnd,
            c.CashCodeId, c.CashCodeName,
            c.CreditCardCodeId, c.CreditCardCodeName,
            c.UnEarnedRevenueCode, c.UnEarnedRevenueName,
            c.SalesCodeId, c.SalesCodeName,
            c.CheuqeCodeId, c.CheuqeCodeName,
            c.CouponCodeId, c.CouponCodeTitle,
            c.ContributionCodeId, c.ContributionCodeName,
            c.ComplementaryCode, c.ComplementaryTitle,
            c.NonRevSalesCode, c.NonRevSalesTitle,
            c.ServiceCode, c.ServiceTitle
        });
    }
}
