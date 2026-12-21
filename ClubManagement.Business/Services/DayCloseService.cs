using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Day Close &amp; Account Posting, legacy frmSorolBookPosting (LoadAllJournalAmount + btnSorolPosting_Click):
/// - Load builds the day's 17 journals from the legacy queries and shows their debit totals;
/// - Post refuses a closed day and today's date, sends the journals to SOROL, and only when SOROL answers
///   code 200 writes the DayClose row (which stops further sales on that date);
/// - a SOROL refusal is written to DayCloseErrorLog, except when a voucher's debit and credit differ, which legacy
///   reported without logging.
/// Web differences: the journals are built again on the server when posting (legacy posted what the form had loaded,
/// even after the date was changed); a future date is refused; only one posting runs at a time.
/// </summary>
public class DayCloseService : IDayCloseService
{
    private static readonly SemaphoreSlim PostingLock = new(1, 1);

    private readonly IDayCloseRepository _repo;
    private readonly ISorolClient _sorol;
    private readonly TimeProvider _clock;

    public DayCloseService(IDayCloseRepository repo, ISorolClient sorol, TimeProvider clock)
    {
        _repo = repo;
        _sorol = sorol;
        _clock = clock;
    }

    private DateTime Now => _clock.GetLocalNow().DateTime;

    public async Task<Result<DayCloseLoadDto>> LoadAsync(DateTime? date)
    {
        if (date == null)
            return Result<DayCloseLoadDto>.Fail("Choose the day close date.");
        var day = date.Value.Date;
        var build = await BuildAsync(day, string.Empty);
        return Result<DayCloseLoadDto>.Success(new DayCloseLoadDto
        {
            Date = day,
            ServerDate = Now.Date,
            LastClosedDate = await _repo.GetLastClosedDateAsync(),
            IsClosed = await _repo.IsDayClosedAsync(day),
            PostingConfigured = _sorol.IsConfigured,
            Amounts = build.Amounts,
            Journals = build.Journals.Select(Summarise).ToList(),
            Notes = build.Notes,
        });
    }

    public async Task<Result> PostAsync(DateTime? date, string userId)
    {
        if (date == null)
            return Result.Fail("Choose the day close date.");
        var day = date.Value.Date;

        if (!await PostingLock.WaitAsync(TimeSpan.Zero))
            return Result.Fail("Another day close is being posted. Try again when it has finished.");
        try
        {
            if (await _repo.IsDayClosedAsync(day))
                return Result.Fail("Day Already closed");
            var today = Now.Date;
            if (day == today)
                return Result.Fail("Current Date Closing Is Not Possible");
            if (day > today)
                return Result.Fail("A future date can't be closed.");
            if (!_sorol.IsConfigured)
                return Result.Fail("SOROL posting is not set up on the server (Sorol:ApiBaseUrl), so the day can't be closed.");

            var build = await BuildAsync(day, userId);
            var outcome = await _sorol.PostAsync(build.Journals);

            switch (outcome.Status)
            {
                case SorolPostStatus.Accepted:
                    var a = build.Amounts;
                    var saved = await _repo.InsertDayCloseAsync(new DayCloseRecord
                    {
                        DayCloseDate = day,
                        PurchaseAmt = a.Purchase,
                        DamageAmount = a.Damage,
                        COGSAmt = a.Cogs,
                        InventoryWriteOnAmt = a.InventoryWriteOn,
                        InventoryWriteOffAmt = a.InventoryWriteOff,
                        RestaurentSalesAmt = a.RestaurantSales,
                        BakerySalesAmt = a.BakerySales,
                        BeverageSalesAmt = a.BeverageSales,
                        SaleAmt = a.TotalSales,
                        SubscriptionAmt = a.Subscription,
                        VenueBookingAmt = a.VenueBooking,
                        VenueBookingCancelAmt = a.VenueBookingRefund,
                        ServiceAmt = a.ServiceSale,
                        EventTicketAmt = a.EventTicket,
                        EventCancelAmt = a.EventRefund,
                        TopUpAmt = a.TopUp,
                        PostedDate = Now,
                        PostedBy = userId,
                    });
                    return saved
                        ? Result.Success("Day closed Successfully")
                        : Result.Fail("SOROL accepted the journals, but the day was already closed by someone else.");

                case SorolPostStatus.Rejected:
                    var unbalanced = FirstUnbalanced(build.Journals);
                    if (unbalanced != null)
                        return Result.Fail(unbalanced);
                    await _repo.InsertErrorLogAsync(day, outcome.Message, Now, userId);
                    return Result.Fail($"SOROL refused the posting. Code: {outcome.Code}\n{outcome.Message}");

                case SorolPostStatus.HttpError:
                    await _repo.InsertErrorLogAsync(day, outcome.Message, Now, userId);
                    return Result.Fail($"SOROL answered with an error: {outcome.Code}\n{outcome.Message}");

                case SorolPostStatus.AuthenticationFailed:
                    return Result.Fail("Authentication Failed" + (string.IsNullOrWhiteSpace(outcome.Message) ? "" : "\n" + outcome.Message));

                default:
                    return Result.Fail(outcome.Message);
            }
        }
        finally
        {
            PostingLock.Release();
        }
    }

    // ---------- Journals (legacy Load* methods) ----------

    private sealed record Build(List<SorolJournal> Journals, DayCloseAmounts Amounts, List<string> Notes);

    private async Task<Build> BuildAsync(DateTime date, string userId)
    {
        var now = Now;
        var journals = new List<SorolJournal>();
        var amounts = new DayCloseAmounts();
        var notes = new List<string>();

        SorolJournal NewJournal(string type, string remark) => new()
        {
            AccountType = "JV",
            TransectionType = type,
            Date = date,
            ChequeNo = null,
            CostCenterID = string.Empty,
            CompanyShortCode = string.Empty,
            Remark = remark,
            CreateBy = userId,
            CreateDate = now,
            ChequeDate = null,
        };

        // Legacy added a journal only when one of its vouchers had a debit line.
        void Add(SorolJournal journal)
        {
            if (journal.Transections.Any(t => t.Debit.Count > 0))
                journals.Add(journal);
        }

        SorolJournal Grouped<TKey>(string type, string remark, List<JournalRawLine> rows, Func<JournalRawLine, TKey> key)
        {
            var journal = NewJournal(type, remark);
            journal.Transections = rows.GroupBy(key).Select((g, i) => Voucher(i + 1, g)).ToList();
            return journal;
        }

        SorolJournal Single(string type, string remark, List<JournalRawLine> rows)
        {
            var journal = NewJournal(type, remark);
            journal.Transections = new List<SorolTransection> { Voucher(1, rows) };
            return journal;
        }

        var purchase = Grouped("Purchase", "Purchase", await _repo.GetPurchaseAsync(date), r => r.SupplierID);
        amounts.Purchase = DebitTotal(purchase);
        Add(purchase);

        var purchaseReturn = Grouped("Purchase Return", "Purchase Return", await _repo.GetPurchaseReturnAsync(date), r => r.SupplierID);
        amounts.PurchaseReturn = DebitTotal(purchaseReturn);
        Add(purchaseReturn);

        var damage = Grouped("Damage", "Damage", await _repo.GetDamageAsync(date), r => r.SupplierID);
        amounts.Damage = DebitTotal(damage);
        Add(damage);

        var cogsRow = await _repo.GetCogsAsync(date);
        if (cogsRow != null)
        {
            var cogs = NewJournal("COGS", "COGS");
            cogs.Transections = new List<SorolTransection>
            {
                new()
                {
                    TransectionNO = 1,
                    Debit = { new SorolJournalLine { ActCode = cogsRow.ActCodeDr, ActName = cogsRow.ActName, ActAmount = cogsRow.ActAmount, ActDescript = cogsRow.ActDescript } },
                    Credit = { new SorolJournalLine { ActCode = cogsRow.ActCodeCr, ActName = cogsRow.ActName, ActAmount = cogsRow.ActAmount, ActDescript = cogsRow.ActDescript } },
                },
            };
            amounts.Cogs = DebitTotal(cogs);
            Add(cogs);
        }

        var writeOn = Single("Inventory Adjustment (write on)", "Inventory Adjustment (write on)", await _repo.GetInventoryWriteOnAsync(date));
        amounts.InventoryWriteOn = DebitTotal(writeOn);
        Add(writeOn);

        var writeOff = Single("Inventory Adjustment (write off)", "Inventory Adjustment (write off)", await _repo.GetInventoryWriteOffAsync(date));
        amounts.InventoryWriteOff = DebitTotal(writeOff);
        Add(writeOff);

        var restaurantRows = await _repo.GetSalesAsync(date, 0);
        if (restaurantRows.Count == 0)
            notes.Add("No restaurant sales found.");
        var restaurant = Grouped("Sales Restaurent", "Credit sales", restaurantRows, r => r.SorolCustomerId);
        amounts.RestaurantSales = DebitTotal(restaurant);
        amounts.RestaurantVat = SalesVat(restaurantRows);
        Add(restaurant);

        var bakeryRows = await _repo.GetSalesAsync(date, 1002);
        var bakery = Grouped("Sales Bakery", "Credit sales", bakeryRows, r => r.SorolCustomerId);
        amounts.BakerySales = DebitTotal(bakery);
        amounts.BakeryVat = SalesVat(bakeryRows);
        Add(bakery);

        var beverageRows = await _repo.GetSalesAsync(date, 1004);
        var beverage = Grouped("Sales Beverage", "Credit sales", beverageRows, r => r.SorolCustomerId);
        amounts.BeverageSales = DebitTotal(beverage);
        amounts.BeverageVat = SalesVat(beverageRows);
        Add(beverage);

        amounts.TotalSales = amounts.RestaurantSales + amounts.BakerySales + amounts.BeverageSales;
        amounts.TotalSalesVat = amounts.RestaurantVat + amounts.BakeryVat + amounts.BeverageVat;

        var subscription = Grouped("Subscription", "Subscription", await _repo.GetSubscriptionAsync(date), r => r.SorolCustomerId);
        amounts.Subscription = DebitTotal(subscription);
        Add(subscription);

        var venueRows = await _repo.GetVenueBookingAsync(date);
        var venue = Grouped("Venue Booking", "Venue Booking", venueRows, r => r.SorolCustomerId);
        amounts.VenueBooking = DebitTotal(venue);
        amounts.VenueVat = MarkedVat(venueRows);
        Add(venue);

        var venueCancel = Grouped("Venue Booking (Cancel)", "Venue Booking (Cancel)", await _repo.GetVenueBookingCancelAsync(date), r => r.SorolCustomerId);
        amounts.VenueBookingRefund = DebitTotal(venueCancel);
        Add(venueCancel);

        var serviceRows = await _repo.GetServiceBookingAsync(date);
        var service = Grouped("Service Booking", "Service Booking", serviceRows, r => r.SorolCustomerId);
        amounts.ServiceSale = DebitTotal(service);
        amounts.ServiceVat = MarkedVat(serviceRows);
        Add(service);

        // Legacy named the refund journal "Service Booking" too.
        var serviceRefund = Grouped("Service Booking", "Service Booking", await _repo.GetServiceBookingCancelAsync(date), r => r.SorolCustomerId);
        amounts.ServiceRefund = DebitTotal(serviceRefund);
        Add(serviceRefund);

        var eventRows = await _repo.GetEventBookingAsync(date);
        var eventBooking = Grouped("Event Booking", "Event Booking", eventRows, r => r.SorolCustomerId);
        amounts.EventTicket = DebitTotal(eventBooking);
        // Legacy summed lines described "Event Amount", which no line ever is (always 0); the VAT lines are marked "(VAT)".
        amounts.EventVat = MarkedVat(eventRows);
        Add(eventBooking);

        var eventCancel = Grouped("Event Booking (Cancel)", "Event Booking (Cancel)", await _repo.GetEventBookingCancelAsync(date), r => r.SorolCustomerId);
        amounts.EventRefund = DebitTotal(eventCancel);
        Add(eventCancel);

        var collectionRows = await _repo.GetCollectionAsync(date);
        var collection = Grouped("Collection", "Collection", collectionRows, r => (r.SorolCustomerId, r.PayType));
        amounts.TopUp = collectionRows.Where(r => r.DrCr == "DR").Sum(r => r.ActAmount);
        Add(collection);

        return new Build(journals, amounts, notes);
    }

    private static SorolTransection Voucher(int number, IEnumerable<JournalRawLine> rows)
    {
        var list = rows.ToList();
        return new SorolTransection
        {
            TransectionNO = number,
            Debit = list.Where(r => r.DrCr == "DR").Select(Line).ToList(),
            Credit = list.Where(r => r.DrCr == "CR").Select(Line).ToList(),
        };
    }

    private static SorolJournalLine Line(JournalRawLine r) => new()
    {
        ActCode = r.ActCode,
        ActName = r.ActName,
        ActAmount = r.ActAmount,
        ActDescript = r.ActDescript,
    };

    private static decimal DebitTotal(SorolJournal journal) =>
        journal.Transections.SelectMany(t => t.Debit).Sum(d => d.ActAmount);

    /// <summary>Legacy sales VAT: credit lines described with both "VAT" and "Amount".</summary>
    private static decimal SalesVat(List<JournalRawLine> rows) =>
        rows.Where(r => r.DrCr == "CR" && r.ActDescript != null && r.ActDescript.Contains("VAT") && r.ActDescript.Contains("Amount"))
            .Sum(r => r.ActAmount);

    /// <summary>Legacy venue / service VAT: credit lines described with "(VAT)".</summary>
    private static decimal MarkedVat(List<JournalRawLine> rows) =>
        rows.Where(r => r.DrCr == "CR" && r.ActDescript != null && r.ActDescript.Contains("(VAT)", StringComparison.OrdinalIgnoreCase))
            .Sum(r => r.ActAmount);

    private static DayCloseJournalSummary Summarise(SorolJournal journal) => new()
    {
        TransectionType = journal.TransectionType,
        Vouchers = journal.Transections.Count,
        Debit = DebitTotal(journal),
        Credit = journal.Transections.SelectMany(t => t.Credit).Sum(c => c.ActAmount),
        Unbalanced = journal.Transections.Count(t =>
            Math.Round(t.Debit.Sum(d => d.ActAmount), 2) != Math.Round(t.Credit.Sum(c => c.ActAmount), 2)),
    };

    /// <summary>Legacy's check after a refusal: the first voucher whose totals differ, in its wording.</summary>
    private static string? FirstUnbalanced(List<SorolJournal> journals)
    {
        foreach (var journal in journals)
        {
            foreach (var t in journal.Transections)
            {
                var debit = t.Debit.Sum(d => d.ActAmount);
                var credit = t.Credit.Sum(c => c.ActAmount);
                if (Math.Round(debit, 2) != Math.Round(credit, 2))
                    return $"INVALID DEBIT OR CREDIT: Totals do not match! {journal.TransectionType} voucher {t.TransectionNO}, " +
                           $"Total Debit: {debit}, Total Credit: {credit}";
            }
        }
        return null;
    }
}
