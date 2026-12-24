using ClubManagement.Data.Interfaces;
using ClubManagement.Models.CustomerDisplay;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy KOTProcessingRepository.SelectAll() as frmCustomerDisplayNew used it. A KOT is shown when:
///  - its status is NEW, PROCESSING or COMPLETE and its ServeDate is today;
///  - it has a sale line whose item belongs to a department that exists and has a user with that KitchenId
///    (legacy inner joins Items, Department and UsersSM);
///  - the line's invoice has its SSummary row and its member is in Customer.
/// Legacy also read DELIVERED orders, but with TOP (0), so none were ever shown; that read is left out.
///
/// Read in small steps, as KitchenDisplayRepository does, because one query joining everything took about a minute
/// on the live database (Sale has about 715,000 rows and no index on KOT): today's open KOTs first (nothing more is
/// read when there are none), then their sale lines with KOT IN (open KOTs), then the invoices and members by key.
/// Items.Department is text holding the department id; it is compared as text (legacy converted it to a number,
/// which fails the whole read on one non-numeric value). No TRY_CONVERT: the live database's compatibility level
/// does not have it.
/// </summary>
public class CustomerDisplayRepository : ICustomerDisplayRepository
{
    private const string OpenToday = "KOTStatus IN ('NEW', 'PROCESSING', 'COMPLETE') AND ServeDate >= @From AND ServeDate < @To";

    private readonly IDbConnectionFactory _connectionFactory;

    public CustomerDisplayRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<List<CustomerDisplayRow>> GetOpenOrdersAsync(DateTime today)
    {
        var range = new { From = today.Date, To = today.Date.AddDays(1) };
        using var db = _connectionFactory.CreateConnection();

        var kots = (await db.QueryAsync<OpenKot>($"SELECT KOT AS Kot, KOTStatus AS KotStatus FROM dbo.KOTProcessing WHERE {OpenToday}", range)).ToList();
        if (kots.Count == 0)
            return new();

        var sql = $@"
SELECT DISTINCT s.KOT AS Kot, s.Invoice, s.Area, s.TblNo, s.PrvCusID AS PrvCusId, LTRIM(RTRIM(i.Department)) AS Department
FROM   dbo.Sale s
INNER  JOIN dbo.Items i ON i.Item_id = s.Item_id
WHERE  s.KOT IN (SELECT KOT FROM dbo.KOTProcessing WHERE {OpenToday});

SELECT DISTINCT CAST(d.ID AS nvarchar(30)) FROM dbo.Department d INNER JOIN dbo.UsersSM u ON u.KitchenId = d.ID;";
        List<OpenKotLine> lines;
        HashSet<string> staffedKitchens;
        using (var grid = await db.QueryMultipleAsync(sql, range))
        {
            lines = (await grid.ReadAsync<OpenKotLine>()).ToList();
            staffedKitchens = (await grid.ReadAsync<string>()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        lines = lines.Where(l => l.Department is not null && staffedKitchens.Contains(l.Department)).ToList();
        if (lines.Count == 0)
            return new();

        var invoices = lines.Select(l => l.Invoice).Where(v => !string.IsNullOrEmpty(v)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var customers = lines.Select(l => l.PrvCusId).Where(v => !string.IsNullOrEmpty(v)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (invoices.Count == 0 || customers.Count == 0)
            return new();

        Dictionary<string, DateTime?> saleTimes;
        Dictionary<string, Member> members;
        using (var grid = await db.QueryMultipleAsync(@"
SELECT Invoice, SaleDT FROM dbo.SSummary WHERE Invoice IN @Invoices;
SELECT PrvCusID AS PrvCusId, MembershipNo, CusName FROM dbo.Customer WHERE PrvCusID IN @Customers;",
            new { Invoices = invoices, Customers = customers }))
        {
            saleTimes = (await grid.ReadAsync<(string Invoice, DateTime? SaleDT)>())
                .GroupBy(r => r.Invoice.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().SaleDT, StringComparer.OrdinalIgnoreCase);
            members = (await grid.ReadAsync<Member>())
                .GroupBy(m => m.PrvCusId.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        }

        var statusOf = kots.GroupBy(k => k.Kot, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().KotStatus, StringComparer.OrdinalIgnoreCase);
        var rows = new List<CustomerDisplayRow>();
        foreach (var l in lines)
        {
            // The legacy inner joins: the invoice's SSummary row and the member must exist.
            if (!statusOf.TryGetValue(l.Kot, out var status)
                || !saleTimes.TryGetValue(l.Invoice!.Trim(), out var saleDt)
                || !members.TryGetValue(l.PrvCusId!.Trim(), out var member))
                continue;
            rows.Add(new CustomerDisplayRow
            {
                Kot = l.Kot,
                KotStatus = status,
                Invoice = l.Invoice,
                Area = l.Area,
                TblNo = l.TblNo,
                SaleDT = saleDt,
                MembershipNo = member.MembershipNo,
                CusName = member.CusName
            });
        }
        return rows;
    }

    private sealed class OpenKot
    {
        public string Kot { get; set; } = string.Empty;
        public string? KotStatus { get; set; }
    }

    private sealed class OpenKotLine
    {
        public string Kot { get; set; } = string.Empty;
        public string? Invoice { get; set; }
        public string? Area { get; set; }
        public string? TblNo { get; set; }
        public string? PrvCusId { get; set; }
        public string? Department { get; set; }
    }

    private sealed class Member
    {
        public string PrvCusId { get; set; } = string.Empty;
        public string? MembershipNo { get; set; }
        public string? CusName { get; set; }
    }
}
