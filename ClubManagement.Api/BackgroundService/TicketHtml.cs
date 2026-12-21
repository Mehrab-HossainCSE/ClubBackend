using System.Globalization;
using System.Net;
using System.Text;
using ClubManagement.Models.BackgroundService;

namespace ClubManagement.Api.BackgroundService;

/// <summary>Club name and logo in the heading of a ticket (Company Setup).</summary>
public record TicketHeading(string CompanyName, string? LogoFile);

/// <summary>A line as it prints on the KOT. A partly voided line prints twice: what is left, and what was cancelled.</summary>
public record KotLine(KotRow Row, bool IsVoid, decimal Quantity)
{
    /// <summary>The rows of SP_ReportInvoiceKOT: 'S' for what is still sold, then 'V' for what was voided.</summary>
    public static List<KotLine> From(IEnumerable<KotRow> rows)
    {
        var lines = new List<KotLine>();
        foreach (var row in rows)
        {
            // A main item without cost and price only carries its options: the procedure shows its quantity as 0.
            var isPlaceholder = row is { OptionsID: "", AddonsID: "", CPU: 0, RPU: 0 };
            if (row.SQty - row.rQty > 0) lines.Add(new KotLine(row, false, isPlaceholder ? 0 : row.SQty - row.rQty));
            if (row.rQty > 0) lines.Add(new KotLine(row, true, isPlaceholder ? 0 : row.rQty));
        }
        return lines.OrderBy(l => l.IsVoid).ToList();   // keeps the item order within each part
    }
}

/// <summary>
/// The HTML of the tickets, after the British Club Crystal reports rptInvoice and rptKOT: same fields, order and formulas.
/// HtmlRenderer prints it and knows HTML 4 and CSS 2: lay out with tables, not flex or grid.
/// </summary>
public static class TicketHtml
{
    private const string Style = @"
body { margin: 0; font-family: Arial; font-size: 9pt; color: #000; }
table { width: 100%; border-spacing: 0; border-collapse: collapse; }
table, tr { page-break-inside: avoid; }
td, th { padding: 1px 2px; vertical-align: top; text-align: left; font-weight: normal; }
.c { text-align: center; }
.r { text-align: right; }
.b { font-weight: bold; }
.club { text-align: center; font-size: 15pt; font-weight: bold; }
.title { text-align: center; font-size: 11pt; font-weight: bold; }
.orderno { text-align: right; font-size: 24pt; }
.label { width: 34%; }
.items { margin-top: 6px; font-size: 8pt; }
.items th { border-top: 1px solid #000; border-bottom: 1px solid #000; }
.line td { border-top: 1px dashed #000; }
.void { text-decoration: line-through; }
.total td { border-top: 1px solid #000; font-weight: bold; }
.note { font-style: italic; }
.foot { margin-top: 10px; text-align: center; }";

    public static string Invoice(IReadOnlyList<InvoiceRow> rows, TicketHeading heading)
    {
        var first = rows[0];
        var last = rows[^1];   // the report's footer prints the last line's amounts
        var html = Start(heading, null, $"{(first.rQty > 0 ? "Void Invoice" : "Invoice")} {first.Reprint}", first.OrderFrom);

        html.Append("<table>");
        Field(html, "Invoice No :", first.Invoice);
        Field(html, "Date :", DateText(first.SaleDT));
        Field(html, "Area :", first.Area);
        Field(html, "Table :", first.TblNo);
        Field(html, "Waiter :", first.WaiterName);
        Field(html, "Service :", first.ServiceName);
        Field(html, "Member :", first.CusName, bold: true);
        Field(html, "Mem no :", first.MembershipNO);
        html.Append("</table>");

        html.Append("<table class='items'><tr><th style='width:44%'>Items</th><th class='r' style='width:12%'>Qty</th>")
            .Append("<th class='r' style='width:21%'>Price</th><th class='r' style='width:23%'>Amount</th></tr>");
        decimal subTotal = 0;
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var amount = row.RPU * row.SQty;
            subTotal += amount;
            html.Append(i == 0 ? "<tr>" : "<tr class='line'>")
                .Append($"<td>{Text(row.ItemName)}</td><td class='r b'>{Quantity(row.SQty)}</td>")
                .Append($"<td class='r'>{Money(row.RPU)}</td><td class='r'>{Money(amount)}</td></tr>");
            if (!string.IsNullOrWhiteSpace(row.Instruction))
                html.Append($"<tr><td colspan='4' class='note'>{Lines(row.Instruction)}</td></tr>");
        }
        html.Append("</table>");

        html.Append($"<table><tr class='total'><td style='width:65%'>Sub Total :</td><td class='r'>{Money(subTotal)}</td></tr>");
        Amount(html, $"Service charge {ServiceChargeRate(last.ServiceName)}", rows.Sum(r => r.ServiceCharge ?? 0));
        Amount(html, "VAT(5%)", rows.Sum(r => r.VAT ?? 0));
        Amount(html, "SD", rows.Sum(r => r.ScAmt ?? 0));
        if (last.TotalDiscAmt.HasValue) Amount(html, "Discount Amount", last.TotalDiscAmt.Value);
        html.Append($"<tr class='total'><td>Total :</td><td class='r'>{Money(last.NetAmt ?? 0)}</td></tr>");
        if (last.GBPToUS.HasValue) Amount(html, "Total USD", last.GBPToUS.Value);
        if (last.GBPToBDT.HasValue) Amount(html, "Total BDT", last.GBPToBDT.Value);
        html.Append($"<tr><td class='b'>Previous Balance :</td><td class='r'>{Whole(last.PrvBalance)}</td></tr>")
            .Append($"<tr><td class='b'>Current Balance :</td><td class='r'>{Whole(last.NewBalance)}</td></tr></table>");
        if (!string.IsNullOrWhiteSpace(last.Remarks))
            html.Append($"<table><tr><td class='label'>Order Note :</td><td class='b'>{Text(last.Remarks)}</td></tr></table>");
        html.Append("<div class='foot'>Thank you.<br>System by Mediasoft Data systems ltd.<br>Phone : 55014045</div>");
        return End(html);
    }

    public static string Kot(IReadOnlyList<KotLine> lines, string kitchenName, TicketHeading heading, DateTime now)
    {
        var first = lines[0].Row;
        var html = Start(heading, ShortOrderNo(first.OrderNo), $"{(lines[0].IsVoid ? "Cancel KOT" : "KOT")} {first.Reprint}", first.OrderFrom);

        html.Append("<table>");
        Field(html, "Invoice :", first.Invoice);
        Field(html, "Sale Date :", DateText(first.SaleDT));
        Field(html, "Waiter :", first.WaiterName);
        Field(html, "Area :", first.Area);
        Field(html, "Table :", first.TblNo);
        Field(html, "KOT Name :", kitchenName);
        Field(html, "Service :", first.ServiceName);
        Field(html, "KOT No :", first.KOT);
        if (string.Equals(first.OrderFrom?.Trim(), "MEMBER APP", StringComparison.OrdinalIgnoreCase))
            Field(html, "Serve Date :", DateText(first.ServeDate), bold: true);
        Field(html, "Member :", first.CusName, bold: true);
        Field(html, "Card No :", first.CardNo);
        Field(html, "Mem no :", first.MembershipNO);
        html.Append("</table>");

        html.Append("<table class='items'><tr><th class='b' style='width:64%'>Item</th>")
            .Append("<th class='r' style='width:13%'>Qty</th><th class='r' style='width:23%'>Price</th></tr>");
        foreach (var part in lines.GroupBy(l => l.IsVoid))
        {
            // The report's group heading: S = sold, V = void.
            html.Append($"<tr><td colspan='3' class='b'>{(part.Key ? "V" : "S")}</td></tr>");
            foreach (var line in part)
            {
                var row = line.Row;
                var name = Text(string.IsNullOrWhiteSpace(row.Priority) ? row.ItemName : $"{row.ItemName} {row.Priority} ***");
                html.Append($"<tr class='line'><td>* {(part.Key ? $"<span class='void'>{name}</span>" : name)}</td>")
                    .Append($"<td class='r'>{(part.Key ? $"({Quantity(line.Quantity)})" : Quantity(line.Quantity))}</td>")
                    .Append($"<td class='r'>{Money(row.RPU)}</td></tr>");
                if (!string.IsNullOrWhiteSpace(row.Instruction))
                    html.Append($"<tr><td colspan='3' class='note'>{Lines(row.Instruction)}</td></tr>");
            }
            var reason = part.Key ? part.Select(l => l.Row.VoidReason).LastOrDefault(r => !string.IsNullOrWhiteSpace(r)) : null;
            if (reason != null) html.Append($"<tr><td colspan='3'>{Text(reason)}</td></tr>");
        }
        html.Append($"</table><div style='margin-top:8px'>{DateText(now)}</div>");
        return End(html);
    }

    public static string Test(string printer, TicketHeading heading, string server, string account, DateTime now)
    {
        var html = Start(heading, null, "Printer test", null);
        html.Append("<table>");
        Field(html, "Printer :", printer);
        Field(html, "Server :", server);
        Field(html, "Account :", account);
        Field(html, "Time :", DateText(now));
        html.Append("</table><div class='foot'>The web application can print here.</div>");
        return End(html);
    }

    private static StringBuilder Start(TicketHeading heading, string? orderNo, string title, string? orderFrom)
    {
        var html = new StringBuilder($"<html><head><style>{Style}</style></head><body>");
        if (orderNo != null) html.Append($"<div class='orderno'>{Text(orderNo)}</div>");
        if (heading.LogoFile != null) html.Append($"<div class='c'><img src='{Text(heading.LogoFile)}' height='64'></div>");
        html.Append($"<div class='club'>{Text(heading.CompanyName)}</div><div class='title'>{Text(title)}</div>");
        if (!string.IsNullOrWhiteSpace(orderFrom)) html.Append($"<div class='c'>Order from : {Text(orderFrom)}</div>");
        return html.Append("<div style='height:6px'></div>");
    }

    private static string End(StringBuilder html) => html.Append("</body></html>").ToString();

    private static void Field(StringBuilder html, string label, string? value, bool bold = false) =>
        html.Append($"<tr><td class='label'>{label}</td><td{(bold ? " class='b'" : "")}>{Text(value)}</td></tr>");

    private static void Amount(StringBuilder html, string label, decimal value) =>
        html.Append($"<tr><td class='r'>{Text(label)}</td><td class='r'>{Money(value)}</td></tr>");

    // The report's @ServiceChrg formula.
    private static string ServiceChargeRate(string? service) => service?.Trim() switch
    {
        "Dine In" => "(5%)",
        "Take Away" => "(0%)",
        "Party" => "(10%)",
        _ => ""
    };

    // SP_ReportInvoiceKOT: the last five digits of the order number, without leading zeros.
    private static string ShortOrderNo(string? orderNo)
    {
        var text = orderNo?.Trim() ?? "";
        var tail = text.Length > 5 ? text[^5..] : text;
        return int.TryParse(tail, out var number) ? number.ToString(CultureInfo.InvariantCulture) : tail;
    }

    private static string Text(string? value) => WebUtility.HtmlEncode(value?.Trim() ?? "");
    private static string Lines(string? value) => Text(value).Replace("\r", "").Replace("\n", "<br>");
    private static string Money(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);
    private static string Whole(decimal? value) => value?.ToString("0", CultureInfo.InvariantCulture) ?? "";
    private static string Quantity(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    private static string DateText(DateTime? value) => value?.ToString("dd-MMM-yyyy hh:mm tt", CultureInfo.InvariantCulture) ?? "";
}
