using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.CustomerDisplay;

namespace ClubManagement.Business.Services;

/// <summary>
/// Customer Display: legacy frmCustomerDisplayNew (started from the start screen, no login). Today's open orders,
/// ordered by KOT, with the legacy status wording. Read only. The web shows one row per KOT; legacy's DISTINCT
/// could show a KOT twice when its lines disagreed on area or table.
/// </summary>
public class CustomerDisplayService : ICustomerDisplayService
{
    private readonly ICustomerDisplayRepository _repo;
    private readonly TimeProvider _clock;

    public CustomerDisplayService(ICustomerDisplayRepository repo, TimeProvider clock)
    {
        _repo = repo;
        _clock = clock;
    }

    public async Task<CustomerDisplayResponse> GetAsync()
    {
        var now = _clock.GetLocalNow().DateTime;
        var rows = await _repo.GetOpenOrdersAsync(now);

        var orders = rows
            .Where(r => !string.IsNullOrWhiteSpace(r.Kot))
            .GroupBy(r => r.Kot.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var r = g.First();
                var status = r.KotStatus?.Trim().ToUpperInvariant() ?? string.Empty;
                return new CustomerDisplayOrderDto
                {
                    Kot = g.Key,
                    KotNumber = KitchenDisplayService.KotNumber(g.Key),
                    Status = status,
                    StatusText = StatusText(status),
                    MemberName = r.CusName?.Trim() ?? string.Empty,
                    MembershipNo = r.MembershipNo?.Trim() ?? string.Empty,
                    TableNo = r.TblNo?.Trim() ?? string.Empty,
                    Area = r.Area?.Trim() ?? string.Empty,
                    OrderTime = r.SaleDT
                };
            })
            .OrderBy(o => o.Kot, StringComparer.Ordinal)
            .ToList();

        return new CustomerDisplayResponse { Orders = orders, LoadedAt = now };
    }

    /// <summary>The legacy query's CASE on KOTStatus.</summary>
    public static string StatusText(string status) => status switch
    {
        KotStatuses.New => "Order Received",
        KotStatuses.Processing => "Being Prepared",
        KotStatuses.Complete => "Ready to Serve",
        _ => status
    };
}
