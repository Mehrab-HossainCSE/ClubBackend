using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>Day Close &amp; Account Posting: legacy SorolDataRepositories journal queries, DayCloseCL and DayCloseErrorLog.</summary>
public interface IDayCloseRepository
{
    Task<bool> IsDayClosedAsync(DateTime date);
    Task<DateTime?> GetLastClosedDateAsync();

    Task<List<JournalRawLine>> GetPurchaseAsync(DateTime date);
    Task<List<JournalRawLine>> GetPurchaseReturnAsync(DateTime date);
    Task<List<JournalRawLine>> GetDamageAsync(DateTime date);
    Task<JournalCogsLine?> GetCogsAsync(DateTime date);
    Task<List<JournalRawLine>> GetInventoryWriteOnAsync(DateTime date);
    Task<List<JournalRawLine>> GetInventoryWriteOffAsync(DateTime date);
    /// <summary>sp_JV_GetSalesBevarageOrBekJournalOPT: 0 = restaurant (every other department), 1002 bakery, 1004 beverage.</summary>
    Task<List<JournalRawLine>> GetSalesAsync(DateTime date, int department);
    Task<List<JournalRawLine>> GetSubscriptionAsync(DateTime date);
    Task<List<JournalRawLine>> GetVenueBookingAsync(DateTime date);
    Task<List<JournalRawLine>> GetVenueBookingCancelAsync(DateTime date);
    Task<List<JournalRawLine>> GetServiceBookingAsync(DateTime date);
    Task<List<JournalRawLine>> GetServiceBookingCancelAsync(DateTime date);
    Task<List<JournalRawLine>> GetEventBookingAsync(DateTime date);
    Task<List<JournalRawLine>> GetEventBookingCancelAsync(DateTime date);
    Task<List<JournalRawLine>> GetCollectionAsync(DateTime date);

    /// <summary>Inserts the DayClose row; false when the date is already closed.</summary>
    Task<bool> InsertDayCloseAsync(DayCloseRecord record);
    Task InsertErrorLogAsync(DateTime date, string errorMessage, DateTime postedTime, string postedBy);
}
