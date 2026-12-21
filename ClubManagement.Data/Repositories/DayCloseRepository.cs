using System.Data;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Day Close &amp; Account Posting. The journal queries are legacy SorolDataRepositories' live queries, unchanged
/// except that the date is a parameter (@Date) instead of text; sales and collection are the same stored procedures.
/// DayClose / DayCloseErrorLog writes are legacy DayCloseCL.DayCloseSave and DayCloseErrorLog.Save.
/// </summary>
public partial class DayCloseRepository : IDayCloseRepository
{
    // The journal queries read Sale (700k+ rows) and SaleRawMaterial; allow them time.
    private const int QueryTimeout = 300;

    private readonly IDbConnectionFactory _connectionFactory;

    public DayCloseRepository(IDbConnectionFactory connectionFactory) => _connectionFactory = connectionFactory;

    public async Task<bool> IsDayClosedAsync(DateTime date)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<int>("SELECT COUNT(1) FROM dbo.DayClose WHERE DayCloseDate = @Date",
            new { Date = date.Date }) > 0;
    }

    public async Task<DateTime?> GetLastClosedDateAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<DateTime?>("SELECT MAX(DayCloseDate) FROM dbo.DayClose");
    }

    private async Task<List<JournalRawLine>> QueryAsync(string sql, DateTime date)
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<JournalRawLine>(sql, new { Date = date.Date }, commandTimeout: QueryTimeout)).ToList();
    }

    public Task<List<JournalRawLine>> GetPurchaseAsync(DateTime date) => QueryAsync(SelectPurchaseByDateSql, date);
    public Task<List<JournalRawLine>> GetPurchaseReturnAsync(DateTime date) => QueryAsync(SelectPurchaseReturnByDateSql, date);
    public Task<List<JournalRawLine>> GetDamageAsync(DateTime date) => QueryAsync(SelectDamageByDateSql, date);

    public async Task<JournalCogsLine?> GetCogsAsync(DateTime date)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.QueryFirstOrDefaultAsync<JournalCogsLine>(SelectCOGSByDateSql, new { Date = date.Date }, commandTimeout: QueryTimeout);
    }

    public Task<List<JournalRawLine>> GetInventoryWriteOnAsync(DateTime date) => QueryAsync(SelectInventoryWriteOnByDateSql, date);
    public Task<List<JournalRawLine>> GetInventoryWriteOffAsync(DateTime date) => QueryAsync(SelectInventoryWriteOffByDateSql, date);

    public async Task<List<JournalRawLine>> GetSalesAsync(DateTime date, int department)
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<JournalRawLine>("dbo.sp_JV_GetSalesBevarageOrBekJournalOPT",
            new { SaleDate = date.Date, DepartmentId = department },
            commandType: CommandType.StoredProcedure, commandTimeout: QueryTimeout)).ToList();
    }

    public Task<List<JournalRawLine>> GetSubscriptionAsync(DateTime date) => QueryAsync(SelectSubscriptionByDateSql, date);
    public Task<List<JournalRawLine>> GetVenueBookingAsync(DateTime date) => QueryAsync(SelectVenueBookingByDateSql, date);
    public Task<List<JournalRawLine>> GetVenueBookingCancelAsync(DateTime date) => QueryAsync(SelectVenueBookingCancelByDateSql, date);
    public Task<List<JournalRawLine>> GetServiceBookingAsync(DateTime date) => QueryAsync(SelectServiceBookingByDateSql, date);
    public Task<List<JournalRawLine>> GetServiceBookingCancelAsync(DateTime date) => QueryAsync(SelectServiceBookingCancelByDateSql, date);
    public Task<List<JournalRawLine>> GetEventBookingAsync(DateTime date) => QueryAsync(SelectEventBookingByDateSql, date);
    public Task<List<JournalRawLine>> GetEventBookingCancelAsync(DateTime date) => QueryAsync(SelectEventBookingCancelByDateSql, date);

    public async Task<List<JournalRawLine>> GetCollectionAsync(DateTime date)
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<JournalRawLine>("dbo.sp_JV_GetCollectionJournal", new { SaleDate = date.Date },
            commandType: CommandType.StoredProcedure, commandTimeout: QueryTimeout)).ToList();
    }

    public async Task<bool> InsertDayCloseAsync(DayCloseRecord record)
    {
        // DayCloseDate is the primary key: a date closed meanwhile is reported, not a second row.
        const string sql = @"
IF EXISTS (SELECT 1 FROM dbo.DayClose WITH (UPDLOCK, HOLDLOCK) WHERE DayCloseDate = @DayCloseDate)
    SELECT 0;
ELSE
BEGIN
    INSERT INTO dbo.DayClose (DayCloseDate, PurchaseAmt, RestaurentSalesAmt, BakerySalesAmt, BeverageSalesAmt, DamageAmount,
        COGSAmt, InventoryWriteOnAmt, InventoryWriteOffAmt, SaleAmt, SubscriptionAmt, VenueBookingAmt, VenueBookingCancelAmt,
        ServiceAmt, EventTicketAmt, EventCancelAmt, TopUpAmt, PostedDate, PostedBy)
    VALUES (@DayCloseDate, @PurchaseAmt, @RestaurentSalesAmt, @BakerySalesAmt, @BeverageSalesAmt, @DamageAmount,
        @COGSAmt, @InventoryWriteOnAmt, @InventoryWriteOffAmt, @SaleAmt, @SubscriptionAmt, @VenueBookingAmt, @VenueBookingCancelAmt,
        @ServiceAmt, @EventTicketAmt, @EventCancelAmt, @TopUpAmt, @PostedDate, @PostedBy);
    SELECT 1;
END";
        using var db = _connectionFactory.CreateConnection();
        db.Open();
        using var tx = db.BeginTransaction();
        var inserted = await db.ExecuteScalarAsync<int>(sql, new
        {
            DayCloseDate = record.DayCloseDate.Date,
            record.PurchaseAmt,
            record.RestaurentSalesAmt,
            record.BakerySalesAmt,
            record.BeverageSalesAmt,
            record.DamageAmount,
            record.COGSAmt,
            record.InventoryWriteOnAmt,
            record.InventoryWriteOffAmt,
            record.SaleAmt,
            record.SubscriptionAmt,
            record.VenueBookingAmt,
            record.VenueBookingCancelAmt,
            record.ServiceAmt,
            record.EventTicketAmt,
            record.EventCancelAmt,
            record.TopUpAmt,
            record.PostedDate,
            record.PostedBy,
        }, tx);
        tx.Commit();
        return inserted == 1;
    }

    public async Task InsertErrorLogAsync(DateTime date, string errorMessage, DateTime postedTime, string postedBy)
    {
        using var db = _connectionFactory.CreateConnection();
        await db.ExecuteAsync(@"
INSERT INTO dbo.DayCloseErrorLog (DayCloseDate, ErrorMessage, PostedTime, PostedBy)
VALUES (@Date, @ErrorMessage, @PostedTime, @PostedBy)",
            new { Date = date.Date, ErrorMessage = errorMessage, PostedTime = postedTime, PostedBy = postedBy });
    }
}
