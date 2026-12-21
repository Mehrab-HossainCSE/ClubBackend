using System.Globalization;
using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;
using static ClubManagement.Models.BackOffice.SalesReportColumnKind;

namespace ClubManagement.Business.Services;

/// <summary>
/// Reports > Sales Report. The rows come from the legacy procedures; the columns, groups, totals and formulas are
/// those of the Crystal reports. The whole report is generated once and kept for a while; the page asks for it in parts.
/// </summary>
public class SalesReportService : ISalesReportService
{
    /// <summary>Legacy GlobalData.ComplementartyCategoryId.</summary>
    private const string ComplementaryCategoryId = "C19";

    /// <summary>Bars in the item chart (legacy drew one for every item sold).</summary>
    private const int ItemChartSize = 20;

    private const string All = SalesReportRequest.All;

    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    private readonly ISalesReportRepository _reports;
    private readonly IReportHeaderService _header;
    private readonly ISalesReportCache _cache;
    private readonly TimeProvider _clock;

    public SalesReportService(ISalesReportRepository reports, IReportHeaderService header, ISalesReportCache cache, TimeProvider clock)
    {
        _reports = reports;
        _header = header;
        _cache = cache;
        _clock = clock;
    }

    public Task<SalesReportLookups> GetLookupsAsync() => _reports.GetLookupsAsync();

    public Task<SalesReportMemberLookups> GetMemberLookupsAsync() => _reports.GetMemberLookupsAsync();

    public async Task<Result<SalesReportPage>> GetAsync(SalesReportKind kind, SalesReportRequest request, string generatedBy)
    {
        var (filter, error) = Read(kind, request);
        if (filter is null)
        {
            return Result<SalesReportPage>.Fail(error);
        }

        return await _cache.PageAsync(_header, $"{kind}|{filter}", request.Refresh, () => BuildAsync(kind, filter),
            request.Page, request.PageSize, request.AllPages, generatedBy);
    }

    // ---------- Filters ----------

    /// <summary>The checked filters. ToString (every value) is the cache key.</summary>
    private sealed record Filter(
        DateTime From, DateTime To, string Type, string CategoryId, string ItemId, int KitchenId, int ServiceTypeId, string WaiterId,
        string Area, string MemberId, string CardNo, int MemberTypeId, int ActiveStatusId, string InvoiceStatus);

    private static (Filter? Filter, string Error) Read(SalesReportKind kind, SalesReportRequest request)
    {
        if (request.FromDate is null)
        {
            return (null, "Choose the start date.");
        }
        if (request.ToDate is null)
        {
            return (null, "Choose the end date.");
        }
        var from = request.FromDate.Value.Date;
        var to = request.ToDate.Value.Date;
        if (from.Year < 1900 || to.Year > 2078) // smalldatetime, the type of SSummary.SaleDT
        {
            return (null, "Choose a valid period.");
        }

        if (kind == SalesReportKind.TimeWise)
        {
            if (!TryTime(request.FromTime, new TimeOnly(0, 0), out var fromTime) || !TryTime(request.ToTime, new TimeOnly(23, 59), out var toTime))
            {
                return (null, "Enter the times as hours and minutes, e.g. 09:30.");
            }
            from += fromTime.ToTimeSpan();
            to += toTime.ToTimeSpan();
        }
        if (from > to)
        {
            return (null, "End date can't be earlier than start date.");
        }

        var types = Types(kind);
        var type = string.IsNullOrWhiteSpace(request.Type) ? types[0] : request.Type.Trim();
        if (!types.Contains(type, StringComparer.Ordinal))
        {
            return (null, "Choose the report type.");
        }

        var status = Value(request.InvoiceStatus).ToUpperInvariant();
        if (status is not (All or "PAID" or "UNPAID"))
        {
            return (null, "Choose the invoice type.");
        }

        var texts = new[] { request.CategoryId, request.ItemId, request.WaiterId, request.Area, request.MemberId, request.CardNo };
        if (texts.Any(t => t?.Length > 50))
        {
            return (null, "One or more filters are not valid.");
        }

        return (new Filter(from, to, type, Value(request.CategoryId), Value(request.ItemId), request.KitchenId, request.ServiceTypeId,
            Value(request.WaiterId), Value(request.Area), Value(request.MemberId), request.CardNo?.Trim() ?? string.Empty,
            request.MemberTypeId, request.ActiveStatusId, status), string.Empty);
    }

    private static string Value(string? text) => string.IsNullOrWhiteSpace(text) ? All : text.Trim();

    private static bool TryTime(string? text, TimeOnly whenEmpty, out TimeOnly time)
    {
        time = whenEmpty;
        return string.IsNullOrWhiteSpace(text) || TimeOnly.TryParseExact(text.Trim(), "HH:mm", Invariant, DateTimeStyles.None, out time);
    }

    private static string[] Types(SalesReportKind kind) => kind switch
    {
        SalesReportKind.ItemWise => new[] { "Summary", "Category", "Complementary", "NonInventory" },
        SalesReportKind.MemberSales or SalesReportKind.AreaWise => new[] { "Summary", "Details" },
        _ => new[] { string.Empty }
    };

    // ---------- Reports ----------

    private Task<SalesReportTable> BuildAsync(SalesReportKind kind, Filter f) => kind switch
    {
        SalesReportKind.SalesSummary => SalesSummaryAsync(f),
        SalesReportKind.SalesDetails => SalesDetailsAsync(f),
        SalesReportKind.WaiterWise => WaiterWiseAsync(f),
        SalesReportKind.ItemWise => ItemWiseAsync(f),
        SalesReportKind.CategoryWise => CategoryWiseAsync(f),
        SalesReportKind.MonthWise => MonthWiseAsync(f),
        SalesReportKind.TopSeller => SellersAsync(f, best: true),
        SalesReportKind.WorstSeller => SellersAsync(f, best: false),
        SalesReportKind.TimeWise => TimeWiseAsync(f),
        SalesReportKind.MemberSales => f.Type == "Details" ? MemberDetailsAsync(f) : MemberSummaryAsync(f),
        SalesReportKind.AreaWise => AreaWiseAsync(f),
        SalesReportKind.SalesVoid => SalesVoidAsync(f),
        SalesReportKind.ProductionVsSale => ProductionVsSaleAsync(f),
        SalesReportKind.PaidUnpaid => PaidUnpaidAsync(f),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };

    private DateTime Now => _clock.GetLocalNow().DateTime;

    // R008, CRSaleSummaryReport: by day, then Sale / Sale Return.
    private async Task<SalesReportTable> SalesSummaryAsync(Filter f)
    {
        var rows = await _reports.GetSalesSummaryAsync(f.From, f.To);
        return new SalesReportTable<SalesInvoiceRow>(rows,
            new[]
            {
                TextField<SalesInvoiceRow>("Invoice", r => r.Invoice),
                TextField<SalesInvoiceRow>("Area", r => r.CounterID),
                TextField<SalesInvoiceRow>("Tbl No", r => r.TblNo),
                MoneyField<SalesInvoiceRow>("Total Item Price", r => r.TotalAmt),
                MoneyField<SalesInvoiceRow>("Service Charge", r => r.ServiceCharge),
                MoneyField<SalesInvoiceRow>("VAT", r => r.VAT),
                MoneyField<SalesInvoiceRow>("Disc Amt", r => r.DiscAmt),
                MoneyField<SalesInvoiceRow>("Sale Amt", r => r.NetAmt)
            },
            new[]
            {
                new SalesReportGroup<SalesInvoiceRow>(r => DayKey(r.SaleDT), r => Day(r.SaleDT), r => $"Date wise total {Day(r.SaleDT)}"),
                new SalesReportGroup<SalesInvoiceRow>(r => r.InvoiceType, r => r.InvoiceType, r => $"Type wise total {r.InvoiceType}")
            })
        { Title = "Invoice Sales Summary Report", Landscape = true, GeneratedAt = Now };
    }

    // R009, CRSalesDetailsReportUrbanSpice: Sales then Sales Cancel, by invoice.
    private async Task<SalesReportTable> SalesDetailsAsync(Filter f)
    {
        var rows = await _reports.GetSalesDetailsAsync(f.From, f.To, f.CategoryId, f.ItemId, f.ServiceTypeId);
        return new SalesReportTable<SalesDetailRow>(rows,
            new[]
            {
                TextField<SalesDetailRow>("Item Name", r => r.ItemName),
                PriceField<SalesDetailRow>("RPU", r => r.RPU),
                QuantityField<SalesDetailRow>("SQty", r => r.SQty),
                MoneyField<SalesDetailRow>("Total Amount", r => r.TotalAmount),
                MoneyField<SalesDetailRow>("Service", r => r.SrvChrg),
                MoneyField<SalesDetailRow>("VAT", r => r.VatAmt),
                MoneyField<SalesDetailRow>("Disc Amt", r => r.DiscAmt),
                MoneyField<SalesDetailRow>("Net Amount", r => r.NetAmount)
            },
            new[]
            {
                new SalesReportGroup<SalesDetailRow>(r => r.GroupName, r => r.GroupName, r => $"Total {r.GroupName}"),
                new SalesReportGroup<SalesDetailRow>(r => r.Invoice, r => $"Invoice No # {r.Invoice}   Date {DayTime(r.SaleDT)}", r => $"Invoice total {r.Invoice}")
            })
        { Title = "Invoice Sale Details Report", GeneratedAt = Now };
    }

    // R010, CRWaiterWiseSalesSummaryRpt. The Crystal report grouped by the user who made the invoice while printing the
    // first invoice's waiter as the heading; here the groups are the waiters the report is about. Same rows and grand total.
    private async Task<SalesReportTable> WaiterWiseAsync(Filter f)
    {
        var rows = await _reports.GetWaiterSalesAsync(f.From, f.To, f.WaiterId);
        return new SalesReportTable<WaiterSaleRow>(rows,
            new[]
            {
                TextField<WaiterSaleRow>("Invoice No", r => r.Invoice),
                TextField<WaiterSaleRow>("Member Id", r => r.MemberId),
                TextField<WaiterSaleRow>("Member Name", r => r.MemberName),
                MoneyField<WaiterSaleRow>("Total", r => r.InvoiceTotal)
            },
            new[]
            {
                new SalesReportGroup<WaiterSaleRow>(r => $"{r.Waiter.Trim()}|{r.WaiterId}", r => $"Waiter: {WaiterName(r)}", r => $"Sub total {WaiterName(r)}"),
                new SalesReportGroup<WaiterSaleRow>(r => DayKey(r.SaleDT), r => Day(r.SaleDT), r => $"Sub total {Day(r.SaleDT)}")
            })
        { Title = "Waiter Wise Sales Summary Report", GeneratedAt = Now };

        static string WaiterName(WaiterSaleRow r) => $"{r.Waiter.Trim()} ({r.WaiterId})";
    }

    // R011: legacy buttons Generate, Generate 2, Complementary and Non Inventory; "Show Graphical Report" is the chart.
    private async Task<SalesReportTable> ItemWiseAsync(Filter f)
    {
        if (f.Type == "Summary")
        {
            // ItemWiseSaleSummaryReport: items, options and add-ons apart.
            var rows = await _reports.GetItemSalesAsync(f.From, f.To, f.CategoryId, f.ItemId, f.KitchenId, f.ServiceTypeId);
            return new SalesReportTable<ItemSaleRow>(rows,
                new[]
                {
                    TextField<ItemSaleRow>("Code", r => r.Item_id),
                    TextField<ItemSaleRow>("Item Name", r => r.ItemName),
                    PriceField<ItemSaleRow>("RPU", r => r.RPU),
                    QuantityField<ItemSaleRow>("Sale Qty", r => r.SaleQty),
                    MoneyField<ItemSaleRow>("Sales Value", r => r.SalesValue),
                    MoneyField<ItemSaleRow>("Service Charge", r => r.ServiceCharge),
                    MoneyField<ItemSaleRow>("VAT", r => r.Vat),
                    MoneyField<ItemSaleRow>("Disc Amt", r => r.DiscAmount),
                    MoneyField<ItemSaleRow>("Total", r => r.SaleAmount)
                },
                new[] { new SalesReportGroup<ItemSaleRow>(r => r.GroupName, r => r.GroupName, r => $"Total {r.GroupName}") }, numbered: true)
            {
                Title = "Item Wise Sale Summary Report", Landscape = true, GeneratedAt = Now, Charts = ItemChart(rows)
            };
        }

        if (f.Type == "Complementary")
        {
            // ItemWiseSaleSummaryReportComplementart: always the complementary category, as legacy.
            var rows = await _reports.GetComplementarySalesAsync(f.From, f.To, ComplementaryCategoryId);
            return new SalesReportTable<ItemSaleRow>(rows,
                new[]
                {
                    TextField<ItemSaleRow>("Item Code", r => r.Item_id),
                    TextField<ItemSaleRow>("Item Name", r => r.ItemName),
                    QuantityField<ItemSaleRow>("Qty", r => r.SaleQty),
                    PriceField<ItemSaleRow>("RPU", r => r.RPU),
                    MoneyField<ItemSaleRow>("Disc Amt", r => r.DiscAmount),
                    MoneyField<ItemSaleRow>("Serv. Charge", r => r.ServiceCharge),
                    MoneyField<ItemSaleRow>("Sale Amount", r => r.SaleAmount)
                },
                ByCategory(), numbered: true)
            { Title = "Complementary Item Wise Sale Summary Report", GeneratedAt = Now };
        }

        // ItemWiseSaleSummaryReport2 / ...NonInventory: the same layout by category.
        var nonInventory = f.Type == "NonInventory";
        var sales = nonInventory
            ? await _reports.GetNonInventorySalesAsync(f.From, f.To, f.CategoryId, f.ItemId, f.KitchenId, f.ServiceTypeId)
            : await _reports.GetItemSalesByCategoryAsync(f.From, f.To, f.CategoryId, f.ItemId, f.KitchenId, f.ServiceTypeId);
        return new SalesReportTable<ItemSaleRow>(sales,
            new[]
            {
                TextField<ItemSaleRow>("Item Code", r => r.Item_id),
                TextField<ItemSaleRow>("Item Name", r => r.ItemName),
                QuantityField<ItemSaleRow>("Qty", r => r.SaleQty),
                PriceField<ItemSaleRow>("RPU", r => r.RPU),
                MoneyField<ItemSaleRow>("Sales Value", r => r.SalesValue),
                MoneyField<ItemSaleRow>("Serv. Charge", r => r.ServiceCharge),
                MoneyField<ItemSaleRow>("VAT", r => r.Vat),
                MoneyField<ItemSaleRow>("Disc Amt", r => r.DiscAmount),
                MoneyField<ItemSaleRow>("Total", r => r.SaleAmount)
            },
            ByCategory(), numbered: true)
        {
            Title = nonInventory ? "Non Inventory Item Sale Summary Report" : "Item Wise Sale Summary Report", Landscape = true, GeneratedAt = Now
        };

        static SalesReportGroup<ItemSaleRow>[] ByCategory() => new[]
        {
            new SalesReportGroup<ItemSaleRow>(r => r.CategoryName, r => $"Category: {r.CategoryName}", r => $"Total {r.CategoryName}")
        };
    }

    /// <summary>The best selling items, options and add-ons by quantity (CRItemWiseGrphicalSalesSummaryReport).</summary>
    private static List<SalesReportChart> ItemChart(List<ItemSaleRow> rows)
    {
        var points = rows.GroupBy(r => r.ItemName.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new SalesReportChartPoint { Label = g.Key, Value = g.Sum(r => r.SaleQty) })
            .Where(p => p.Value > 0)
            .OrderByDescending(p => p.Value).ThenBy(p => p.Label, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (points.Count == 0)
        {
            return new List<SalesReportChart>();
        }
        var title = points.Count > ItemChartSize ? $"Sale quantity, top {ItemChartSize} items" : "Sale quantity by item";
        return new List<SalesReportChart> { new() { Title = title, Kind = Quantity, Points = points.Take(ItemChartSize).ToList() } };
    }

    // R012, CRCategorywiseItemSaleReport.
    private async Task<SalesReportTable> CategoryWiseAsync(Filter f)
    {
        var rows = await _reports.GetCategorySalesAsync(f.From, f.To, f.CategoryId, f.ItemId);
        return new SalesReportTable<CategorySaleRow>(rows.OrderBy(r => r.Category_Name, StringComparer.OrdinalIgnoreCase),
            new[]
            {
                TextField<CategorySaleRow>("Category Name", r => r.Category_Name),
                QuantityField<CategorySaleRow>("Sale Qty", r => r.SQty),
                MoneyField<CategorySaleRow>("Sale Amount", r => r.NetAmt)
            }, numbered: true)
        {
            Title = "Category Wise Item Sale Report", NumberTitle = "SL No", GeneratedAt = Now,
            Charts = new List<SalesReportChart>
            {
                Chart("Sale amount by category", Money, rows.OrderByDescending(r => r.NetAmt), r => r.Category_Name, r => r.NetAmt),
                Chart("Sale quantity by category", Quantity, rows.OrderByDescending(r => r.SQty), r => r.Category_Name, r => r.SQty)
            }
        };
    }

    // R013, MonthWiseSaleReport: every month of the period, also those without sales.
    private async Task<SalesReportTable> MonthWiseAsync(Filter f)
    {
        var rows = await _reports.GetMonthSalesAsync(f.From, f.To, f.CategoryId, f.ItemId);
        return new SalesReportTable<MonthSaleRow>(rows,
            new[]
            {
                TextField<MonthSaleRow>("Month", r => r.MonthWise),
                MoneyField<MonthSaleRow>("Amount", r => r.NetAMount)
            }, numbered: true)
        {
            Title = "Month Wise Sale Report", NumberTitle = "SL No.", GeneratedAt = Now,
            Charts = new List<SalesReportChart> { Chart("Sale amount by month", Money, rows, r => r.MonthWise, r => r.NetAMount) }
        };
    }

    // R014 / R015, CRTopSellerReport: the procedures return ten items, best or worst first.
    private async Task<SalesReportTable> SellersAsync(Filter f, bool best)
    {
        var rows = await _reports.GetSellersAsync(best, f.From, f.To, f.CategoryId, f.ItemId);
        return new SalesReportTable<SellerRow>(rows,
            new[]
            {
                TextField<SellerRow>("Code", r => r.PrdCode),
                TextField<SellerRow>("Product Name", r => r.PrdName),
                new SalesReportField<SellerRow>("Sale Qty", Quantity, r => r.Sqty),
                PriceField<SellerRow>("Amount", r => r.NetAmt)
            }, numbered: true)
        {
            Title = best ? "Top Seller Report" : "Worst Seller Report", NumberTitle = "Ranking", GeneratedAt = Now,
            Charts = new List<SalesReportChart> { Chart("Sale quantity by item", Quantity, rows, r => r.PrdName, r => r.Sqty) }
        };
    }

    // R016, CRTimeWiseSaleReport: the Crystal report is only a chart; the page also lists the hours.
    private async Task<SalesReportTable> TimeWiseAsync(Filter f)
    {
        var rows = await _reports.GetHourSalesAsync(f.From, f.To, f.CategoryId, f.ItemId);
        return new SalesReportTable<HourSaleRow>(rows,
            new[]
            {
                TextField<HourSaleRow>("Time", r => Hours(r.Saletime)),
                QuantityField<HourSaleRow>("Sale Qty", r => r.Sqty)
            })
        {
            Title = "Time Wise Sale Report", GeneratedAt = Now,
            Charts = new List<SalesReportChart> { Chart("Sale quantity by hour", Quantity, rows, r => Hours(r.Saletime), r => r.Sqty) }
        };

        // "9-10" -> "09:00 - 10:00"
        static string Hours(string text)
        {
            var parts = text.Split('-');
            return parts.Length == 2 ? $"{parts[0].PadLeft(2, '0')}:00 - {parts[1].PadLeft(2, '0')}:00" : text;
        }
    }

    // R017 Summary, CRMemberSaleSummaryReport.
    private async Task<SalesReportTable> MemberSummaryAsync(Filter f)
    {
        var rows = await _reports.GetMemberSalesSummaryAsync(f.From, f.To, f.MemberId, f.CardNo, f.MemberTypeId, f.ServiceTypeId, f.ActiveStatusId);
        return new SalesReportTable<SalesInvoiceRow>(rows,
            new[]
            {
                TextField<SalesInvoiceRow>("Invoice", r => r.Invoice),
                DateField<SalesInvoiceRow>("Date", r => r.SaleDT),
                TextField<SalesInvoiceRow>("Waiter", r => r.Waiter),
                TextField<SalesInvoiceRow>("Area", r => r.CounterID),
                TextField<SalesInvoiceRow>("Tbl No", r => r.TblNo),
                MoneyField<SalesInvoiceRow>("Total Amt", r => r.TotalAmt),
                MoneyField<SalesInvoiceRow>("Service Charge", r => r.ServiceCharge),
                MoneyField<SalesInvoiceRow>("VAT", r => r.VAT),
                MoneyField<SalesInvoiceRow>("HH Discount", r => r.DiscAmt),
                MoneyField<SalesInvoiceRow>("Sale Amt", r => r.NetAmt)
            },
            new[]
            {
                // Legacy: card, then membership no; the subtotal here is per member, also for members without a card.
                new SalesReportGroup<SalesInvoiceRow>(r => $"{r.CardNo}|{r.MembershipNo}",
                    r => $"Card No # {r.CardNo}   Member No # {r.MembershipNo}   Name {r.CusName}", r => $"Total {r.CusName}")
            })
        { Title = "Member Sales Summary Report", Landscape = true, GeneratedAt = Now };
    }

    /// <summary>One line of CRMemberSalesDetailsReport: an item a member bought, added up over the period.</summary>
    private sealed record MemberItem(MemberSaleLine Member, string ItemName, decimal Price, decimal Qty, decimal ItemTotal, decimal Service, decimal Vat, decimal Discount)
    {
        // Crystal formula ItemPriceAmt
        public decimal Net => ItemTotal + Service + Vat;
    }

    // R017 Details, CRMemberSalesDetailsReport: per member, each item once; options and add-ons follow their item.
    private async Task<SalesReportTable> MemberDetailsAsync(Filter f)
    {
        var lines = await _reports.GetMemberSaleLinesAsync(f.From, f.To, f.CategoryId, f.ItemId, f.MemberId, f.CardNo, f.MemberTypeId, f.ServiceTypeId, f.ActiveStatusId);
        var items = lines
            .GroupBy(l => (l.PrvCusId, MainItem: l.MainItem.ToUpperInvariant(), ItemName: l.ItemName.ToUpperInvariant()))
            .Select(g => (g.Key.MainItem, Item: new MemberItem(
                g.First(), g.First().ItemName,
                g.Max(l => l.SQty > 0 ? l.RPU + l.DiscAmt / l.SQty : l.RPU + l.DiscAmt), // Crystal formula RPUDisc
                g.Sum(l => l.SQty), g.Sum(l => l.RPU * l.SQty), g.Sum(l => l.SrvChrg), g.Sum(l => l.VatAmt), g.Sum(l => l.DiscAmt))))
            .OrderBy(x => x.MainItem, StringComparer.Ordinal)
            .Select(x => x.Item);
        return new SalesReportTable<MemberItem>(items,
            new[]
            {
                TextField<MemberItem>("Item Name", r => r.ItemName),
                PriceField<MemberItem>("RPU", r => r.Price),
                QuantityField<MemberItem>("Sqty", r => r.Qty),
                MoneyField<MemberItem>("Item Total", r => r.ItemTotal),
                MoneyField<MemberItem>("Service Chrg", r => r.Service),
                MoneyField<MemberItem>("VAT", r => r.Vat),
                MoneyField<MemberItem>("Discount", r => r.Discount),
                MoneyField<MemberItem>("Net Amount", r => r.Net)
            },
            new[]
            {
                new SalesReportGroup<MemberItem>(r => r.Member.PrvCusId,
                    r => $"Name: {r.Member.CusName}   Memb. No: {r.Member.MembershipNo}   Card No: {r.Member.CardNo}", r => $"Sub total {r.Member.CusName}")
            })
        { Title = "Member wise Sale Details Report", GeneratedAt = Now };
    }

    /// <summary>One line of CRAreaSaleSummaryReport: an item sold in an area.</summary>
    private sealed record AreaItem(string AreaName, string ItemName, decimal Price, decimal Qty, decimal Total, decimal Vat, decimal Service, decimal Net);

    // R018, CRAreaSaleSummaryReport / CRAreaSalesDetailsReport.
    private async Task<SalesReportTable> AreaWiseAsync(Filter f)
    {
        var rows = await _reports.GetAreaSalesAsync(f.From, f.To, f.CategoryId, f.ItemId, f.Area);
        if (f.Type == "Details")
        {
            return new SalesReportTable<AreaSaleRow>(rows,
                new[]
                {
                    TextField<AreaSaleRow>("Item Name", r => r.ItemName),
                    PriceField<AreaSaleRow>("Item Price", r => r.RPU),
                    QuantityField<AreaSaleRow>("Sale Qty", r => r.SQty),
                    MoneyField<AreaSaleRow>("VAT Amount", r => r.VatAmt),
                    MoneyField<AreaSaleRow>("Service Charge", r => r.SrvChrg),
                    MoneyField<AreaSaleRow>("Sale Amount", r => r.NetAmt)
                },
                new[]
                {
                    new SalesReportGroup<AreaSaleRow>(r => r.AreaName, r => AreaTitle(r.AreaName), r => $"Area total {AreaTitle(r.AreaName)}"),
                    new SalesReportGroup<AreaSaleRow>(r => r.Invoice, r => r.Invoice, r => $"Invoice total {r.Invoice}")
                })
            { Title = "Area Wise Sale Details Report", GeneratedAt = Now };
        }

        var items = rows
            .GroupBy(r => (Area: r.AreaName.ToUpperInvariant(), Item: r.ItemName.ToUpperInvariant()))
            .Select(g => new AreaItem(g.First().AreaName, g.First().ItemName, g.Average(r => r.RPU), g.Sum(r => r.SQty),
                g.Sum(r => r.TotalAmt), g.Sum(r => r.VatAmt), g.Sum(r => r.SrvChrg), g.Sum(r => r.NetAmt)))
            .OrderBy(i => i.ItemName, StringComparer.OrdinalIgnoreCase);
        return new SalesReportTable<AreaItem>(items,
            new[]
            {
                TextField<AreaItem>("Item Name", r => r.ItemName),
                PriceField<AreaItem>("RPU", r => r.Price),
                QuantityField<AreaItem>("Sqty", r => r.Qty),
                MoneyField<AreaItem>("Total Amt", r => r.Total),
                MoneyField<AreaItem>("VAT Amt", r => r.Vat),
                MoneyField<AreaItem>("Srv Chrg", r => r.Service),
                MoneyField<AreaItem>("Net Amt", r => r.Net)
            },
            new[] { new SalesReportGroup<AreaItem>(r => r.AreaName, r => AreaTitle(r.AreaName), r => $"Total {AreaTitle(r.AreaName)}") })
        { Title = "Area Wise Sale Summary Report", Landscape = true, GeneratedAt = Now };

        static string AreaTitle(string area) => area.Length == 0 ? "(No area)" : area;
    }

    // R019, CRSalesVoidReport.
    private async Task<SalesReportTable> SalesVoidAsync(Filter f)
    {
        var rows = await _reports.GetSalesVoidsAsync(f.From, f.To, f.CategoryId, f.ItemId);
        return new SalesReportTable<SalesVoidRow>(rows,
            new[]
            {
                DateField<SalesVoidRow>("Date on consumed", r => r.SaleDT),
                DateField<SalesVoidRow>("Date on void", r => r.VoidDate),
                TextField<SalesVoidRow>("Void Item Name", r => r.ItemName),
                TextField<SalesVoidRow>("Membership Id", r => r.MembershipId),
                TextField<SalesVoidRow>("Void Invoice", r => r.Invoice),
                TextField<SalesVoidRow>("Void Reason", r => r.VoidReason),
                QuantityField<SalesVoidRow>("VQty", r => r.SQty),
                MoneyField<SalesVoidRow>("VAT Amt", r => r.VatAmt),
                MoneyField<SalesVoidRow>("Srv Chrg", r => r.SrvChrg),
                MoneyField<SalesVoidRow>("Void Amnt", r => r.VoidAmount)
            })
        { Title = "Sales Void Report", Landscape = true, GeneratedAt = Now };
    }

    // R027, ProductionvsSale: no totals, as legacy.
    private async Task<SalesReportTable> ProductionVsSaleAsync(Filter f)
    {
        var rows = await _reports.GetProductionVsSaleAsync(f.From, f.To);
        return new SalesReportTable<ProductionSaleRow>(
            rows.OrderBy(r => r.ProductionDate).ThenBy(r => r.ItemName, StringComparer.OrdinalIgnoreCase),
            new[]
            {
                TextField<ProductionSaleRow>("Item Id", r => r.ItemId),
                TextField<ProductionSaleRow>("Item Name", r => r.ItemName),
                DateField<ProductionSaleRow>("Production Date", r => r.ProductionDate),
                DateField<ProductionSaleRow>("Expiry Date", r => r.ExpiryDate),
                new SalesReportField<ProductionSaleRow>("Production Qty", Quantity, r => r.ProductionQty),
                DateField<ProductionSaleRow>("Sale Date", r => r.SaleDate),
                new SalesReportField<ProductionSaleRow>("Sale Qty", Quantity, r => r.SaleQty),
                new SalesReportField<ProductionSaleRow>("Balance Qty", Quantity, r => r.BalanceQty),
                PriceField<ProductionSaleRow>("Regular Price", r => r.Item_RegularPrice),
                PriceField<ProductionSaleRow>("Total Value", r => r.TotalValue),
                TextField<ProductionSaleRow>("Unit", r => r.UnitName)
            })
        { Title = "Production vs Sale Report", Landscape = true, GeneratedAt = Now };
    }

    // R031, CRMemberPaidUnpaidInvoiceReport.
    private async Task<SalesReportTable> PaidUnpaidAsync(Filter f)
    {
        var rows = await _reports.GetPaidUnpaidAsync(f.From, f.To, f.InvoiceStatus);
        return new SalesReportTable<PaidUnpaidRow>(rows,
            new[]
            {
                DateField<PaidUnpaidRow>("Sale Date", r => r.SaleDT),
                TextField<PaidUnpaidRow>("Invoice", r => r.Invoice),
                MoneyField<PaidUnpaidRow>("Total Amt", r => r.TotalAmt),
                MoneyField<PaidUnpaidRow>("VAT", r => r.VAT),
                MoneyField<PaidUnpaidRow>("Service Charge", r => r.ServiceCharge),
                MoneyField<PaidUnpaidRow>("Net Amt", r => r.NetAmt),
                TextField<PaidUnpaidRow>("Status", r => r.MemberPayStatus)
            },
            new[]
            {
                new SalesReportGroup<PaidUnpaidRow>(r => r.MembershipNo,
                    r => $"Membership No: {r.MembershipNo}   Name: {r.CusName}   Card No: {r.CardNo}", r => $"Member total {r.CusName}")
            })
        { Title = "Member Paid/Unpaid Sales Summary Report", GeneratedAt = Now };
    }

    // ---------- Columns ----------

    private static SalesReportField<T> TextField<T>(string title, Func<T, string> value) => new(title, SalesReportColumnKind.Text, value);

    private static SalesReportField<T> DateField<T>(string title, Func<T, DateTime?> value) => new(title, Date, r => value(r));

    /// <summary>An amount that isn't added up, e.g. a unit price.</summary>
    private static SalesReportField<T> PriceField<T>(string title, Func<T, decimal> value) => new(title, Money, r => value(r));

    private static SalesReportField<T> MoneyField<T>(string title, Func<T, decimal> value) => new(title, Money, r => value(r), value);

    private static SalesReportField<T> QuantityField<T>(string title, Func<T, decimal> value) => new(title, Quantity, r => value(r), value);

    private static SalesReportChart Chart<T>(string title, string kind, IEnumerable<T> rows, Func<T, string> label, Func<T, decimal> value) => new()
    {
        Title = title,
        Kind = kind,
        Points = rows.Select(r => new SalesReportChartPoint { Label = label(r).Trim(), Value = value(r) }).ToList()
    };

    private static string DayKey(DateTime? date) => date?.ToString("yyyyMMdd", Invariant) ?? string.Empty;

    private static string Day(DateTime? date) => date?.ToString("dd MMM yyyy", Invariant) ?? "(No date)";

    private static string DayTime(DateTime? date) => date?.ToString("dd MMM yyyy h:mm tt", Invariant) ?? string.Empty;
}
