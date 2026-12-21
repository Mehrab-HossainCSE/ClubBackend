using ClubManagement.Models.FrontOffice;

namespace ClubManagement.Business.FrontOffice;

/// <summary>
/// Constants and calculations of the legacy Front Office (SalesNewMenuUI, SaleRepositories).
/// Section numbers refer to docs/front-office-legacy-analysis.md.
/// </summary>
public static class FrontOfficeRules
{
    public const string ShopId = "S01";
    /// <summary>Legacy GlobalData.ComplementartyCategoryId (R5).</summary>
    public const string ComplimentaryCategoryId = "C19";
    public const string OpenItemId = "9999";
    public const string DefaultWaiterId = "9999";
    /// <summary>KOTProcessing.OrderFrom / CustomerLedger.TransactionFrom of orders placed on the web.</summary>
    public const string OrderFrom = "Web";
    /// <summary>The area whose chairs are not booked after a sale (R18).</summary>
    public const string BeverageAreaName = "Beverage";
    /// <summary>The literal counter id the desktop void passes to SP_VoidInvoice.</summary>
    public const string VoidCounterId = "counterID";

    /// <summary>R2/R3: inside the happy-hour window (time of day, both ends included). IsHHEnable is not checked.</summary>
    public static bool InHappyHour(DateTime now, SoftwareConfigRow? config)
    {
        var start = config?.HH_Start?.TimeOfDay ?? TimeSpan.Zero;
        var end = config?.HH_End?.TimeOfDay ?? TimeSpan.Zero;
        return now.TimeOfDay >= start && now.TimeOfDay <= end;
    }

    /// <summary>R4: between 00:00 and 04:00 the sale belongs to the previous day.</summary>
    public static DateTime BusinessDate(DateTime now)
    {
        var seconds = now.TimeOfDay.TotalSeconds;
        return seconds >= 0 && seconds <= 4 * 60 * 60 ? now.AddDays(-1) : now;
    }

    /// <summary>frmMemberSelection: a card number that is not 5 characters is left-padded with zeros.</summary>
    public static string PadCard(string card)
    {
        card = card.Trim();
        return card.Length != 5 ? card.PadLeft(5, '0') : card;
    }

    /// <summary>
    /// FrmCokingInsUI: picked instructions (screen order) joined by CRLF, then CRLF + " ~ " + the free text.
    /// </summary>
    public static (string Text, string Ids) BuildInstruction(IReadOnlyList<CookInstructionDto> picked, string? freeText)
    {
        var text = string.Join("\r\n", picked.Select(p => p.Instruction));
        if (!string.IsNullOrWhiteSpace(freeText))
        {
            text += "\r\n ~ " + freeText;
        }
        var ids = string.Join(",", picked.Select(p => p.Id.ToString("0")));
        return (text, ids);
    }

    /// <summary>
    /// SalesNewMenuUI.GridDataBind totals, reproduced as they are (defect D6):
    /// service charge rounds to whole units and, for C19 option lines, VAT and SD are overwritten, not added.
    /// A C19 item line adds the previous line's amount to the service charge again (stale temp), as in the desktop.
    /// </summary>
    public static ScreenTotals CalculateScreenTotals(IEnumerable<OrderRow> rows, decimal serviceChargePercent)
    {
        decimal subTotal = 0, temp = 0, serviceCharge = 0, vat = 0, sd = 0, memberTotal = 0;
        foreach (var d in rows)
        {
            var amount = d.Qty * d.Rpu;
            if (d.CategoryId != ComplimentaryCategoryId)
            {
                subTotal += amount;
                temp = amount;
                vat += amount * d.Vat / 100;
                sd += amount * d.Sd / 100;
                memberTotal += amount;
            }
            else if (d.IsOptionLine)
            {
                subTotal += amount;
                temp = amount;
                vat = amount * d.Vat / 100;
                sd = amount * d.Sd / 100;
            }
            serviceCharge += decimal.Round(temp * serviceChargePercent / 100, 2);
        }
        serviceCharge = Math.Round(serviceCharge, 0, MidpointRounding.AwayFromZero);
        return new ScreenTotals(subTotal, serviceCharge, vat, sd, subTotal + serviceCharge + vat + sd, memberTotal);
    }

    /// <summary>
    /// R12 (defect D4 reproduced): the net amount already holds service charge, and GlobalSetup.ServiceCharge %
    /// is added again, rounded half-to-even as decimal.Round does.
    /// </summary>
    public static bool IsDailyLimitOver(decimal creditLimit, decimal todaysSale, decimal screenNet, decimal globalServiceChargePercent)
    {
        var limit = Math.Round(creditLimit, 0, MidpointRounding.AwayFromZero);
        if (limit <= 0) return false;
        var memberTotal = screenNet + decimal.Round(screenNet * globalServiceChargePercent / 100);
        return todaysSale + memberTotal > limit;
    }

    /// <summary>"S01" + 7 digits after the highest number so far (GenerateInvoiceNo / GenerateVoidInvoiceNo).</summary>
    public static string NextNumber(string? last, string prefix, int skip, int digits, string outPrefix)
    {
        if (string.IsNullOrEmpty(last))
        {
            return outPrefix + 1.ToString(new string('0', digits));
        }
        decimal.TryParse(last.Length > skip ? last[skip..] : string.Empty, out var value);
        value++;
        return outPrefix + value.ToString(new string('0', digits));
    }
}

public record ScreenTotals(decimal SubTotal, decimal ServiceCharge, decimal Vat, decimal Sd, decimal NetAmount, decimal MemberTotal);
