namespace ClubManagement.Models.BackgroundService;

/// <summary>An order waiting to print: Sale.IsInvoicePrint = 'N' and / or Sale.IsPrinted = 'N'.</summary>
public class PendingPrint
{
    public string OrderNo { get; set; } = string.Empty;
    public string Invoice { get; set; } = string.Empty;
    public bool InvoicePending { get; set; }
    public bool KotPending { get; set; }
}

/// <summary>Where tickets print: an area (invoices) or a kitchen (KOTs).</summary>
public class PrintTarget
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string PrinterName { get; set; } = string.Empty;
}

public class PrintTargets
{
    public List<PrintTarget> Areas { get; set; } = new();
    public List<PrintTarget> Kitchens { get; set; } = new();
}

/// <summary>What both tickets show about the order. Property names are the column names of the legacy procedures.</summary>
public abstract class TicketRow
{
    public string? Invoice { get; set; }
    public string? OrderNo { get; set; }
    public DateTime? SaleDT { get; set; }
    public string? CategoryId { get; set; }
    public string? Area { get; set; }
    public string? TblNo { get; set; }
    public string? WaiterName { get; set; }
    public string? ServiceName { get; set; }
    public string? OrderFrom { get; set; }
    public string? CusName { get; set; }
    public string? MembershipNO { get; set; }
    public string? Reprint { get; set; }
    public string? OptionsID { get; set; }
    public string? ItemName { get; set; }
    public string? Instruction { get; set; }
    public decimal SQty { get; set; }
    public decimal rQty { get; set; }
    public decimal RPU { get; set; }
}

/// <summary>
/// One line of dbo.SP_ReportInvoice. TotalDiscAmt, GBPToUS, GBPToBDT and Remarks are columns that only the
/// British Club version of the procedure returns; they print when they are there.
/// </summary>
public class InvoiceRow : TicketRow
{
    public decimal? ServiceCharge { get; set; }
    public decimal? VAT { get; set; }
    public decimal? ScAmt { get; set; }
    public decimal? NetAmt { get; set; }
    public decimal? PrvBalance { get; set; }
    public decimal? NewBalance { get; set; }
    public decimal? TotalDiscAmt { get; set; }
    public decimal? GBPToUS { get; set; }
    public decimal? GBPToBDT { get; set; }
    public string? Remarks { get; set; }
}

/// <summary>One order line not yet printed in the kitchen.</summary>
public class KotRow : TicketRow
{
    public decimal SalesID { get; set; }
    public string? KOT { get; set; }
    public string? AddonsID { get; set; }
    public string? CardNo { get; set; }
    public string? Priority { get; set; }
    public string? VoidReason { get; set; }
    public DateTime? ServeDate { get; set; }
    public decimal CPU { get; set; }

    /// <summary>Department.ID that cooks the line; text, because Items.Department is.</summary>
    public string? KitchenId { get; set; }
}
