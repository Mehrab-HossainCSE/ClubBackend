using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackOffice;

// The last Global Setup menus: Area, Table, Comments, Service Charge, Void Reason, QB Accounts.
// Lengths are the column sizes; nvarchar(max) text gets a cap the live data stays well under.

// ---------- Area Setup (legacy frmAreaSetup, table Area) ----------

public class AreaSetupDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string PrinterName { get; set; } = string.Empty;

    /// <summary>How many tables the area holds (TablesSetup.TableAreaID).</summary>
    public int TableCount { get; set; }
}

public class AreasResponse
{
    public List<AreaSetupDto> Areas { get; set; } = new();

    /// <summary>Printer names already in use (kitchens and areas), offered as suggestions.</summary>
    public List<string> PrinterNames { get; set; } = new();

    /// <summary>UsersSM.isDeletePermission = 'Y' (legacy shows Delete only then).</summary>
    public bool CanDelete { get; set; }
}

/// <summary>No Id adds an area; an Id updates it. The printer may be left empty, as legacy.</summary>
public class SaveAreaRequest
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Please Input Area Name")]
    [MaxLength(100, ErrorMessage = "Area name can be at most 100 characters.")]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500, ErrorMessage = "Printer name can be at most 500 characters.")]
    public string? PrinterName { get; set; }
}

// ---------- Table Setup (legacy frmTableSetup, tables TablesSetup and ChairSetup) ----------

public class DiningTableDto
{
    public int Id { get; set; }
    public int AreaId { get; set; }
    public string AreaName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int NoOfChair { get; set; }

    /// <summary>Chairs of the table booked right now (ChairBookingDetails).</summary>
    public int BookedChairs { get; set; }
}

public class DiningTablesResponse
{
    public List<DiningTableDto> Tables { get; set; } = new();

    /// <summary>The areas a table can belong to, in AreaId order.</summary>
    public List<AreaOption> Areas { get; set; } = new();

    public bool CanDelete { get; set; }
}

public class AreaOption
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

/// <summary>No Id adds a table; an Id updates it. Saving creates chairs 1..NoOfChair, as legacy.</summary>
public class SaveDiningTableRequest
{
    public int? Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Select the area.")]
    public int AreaId { get; set; }

    [Required(ErrorMessage = "Enter the table name.")]
    [MaxLength(250, ErrorMessage = "Table name can be at most 250 characters.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter the number of chairs.")]
    [Range(1, 100, ErrorMessage = "Number of chairs must be a whole number from 1 to 100.")]
    public int? NoOfChair { get; set; }
}

public enum DiningTableSaveStatus
{
    Saved = 0,
    NameExists = 1,
    NotFound = 2,
    AreaNotFound = 3,
    ChairsBooked = 4
}

// ---------- Comments Setup (legacy FrmCookingInstruction, table CookInstruction) ----------

public class CommentDto
{
    public int Id { get; set; }
    public string Instruction { get; set; } = string.Empty;
}

public class CommentsResponse
{
    public List<CommentDto> Comments { get; set; } = new();
    public bool CanDelete { get; set; }
}

public class SaveCommentRequest
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Instruction is Empty!")]
    [MaxLength(500, ErrorMessage = "Comment can be at most 500 characters.")]
    public string Instruction { get; set; } = string.Empty;
}

// ---------- Service Charge (legacy frmServiceCharge, table ServiceCharge) ----------

public class ServiceChargeDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal ChargePercent { get; set; }
    public decimal VatPercent { get; set; }
}

public class ServiceChargesResponse
{
    public List<ServiceChargeDto> ServiceCharges { get; set; } = new();
    public bool CanDelete { get; set; }
}

/// <summary>
/// No Id adds a service type; an Id updates it. All three fields are required, as legacy.
/// ServiceCharge.ServiceChargePercent / ServiceChargeVAT are decimal(18,2).
/// </summary>
public class SaveServiceChargeRequest
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Enter the title.")]
    [MaxLength(50, ErrorMessage = "Title can be at most 50 characters.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter the service charge percent.")]
    [Range(typeof(decimal), "0", "100", ErrorMessage = "Service charge percent must be from 0 to 100.")]
    public decimal? ChargePercent { get; set; }

    [Required(ErrorMessage = "Enter the VAT percent.")]
    [Range(typeof(decimal), "0", "100", ErrorMessage = "VAT percent must be from 0 to 100.")]
    public decimal? VatPercent { get; set; }
}

// ---------- Void Reason (legacy frmVoidReason, table VoidReason) ----------

public class VoidReasonSetupDto
{
    public int Id { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class VoidReasonsResponse
{
    public List<VoidReasonSetupDto> Reasons { get; set; } = new();
    public bool CanDelete { get; set; }
}

public class SaveVoidReasonRequest
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Reason is required")]
    [MaxLength(500, ErrorMessage = "Reason can be at most 500 characters.")]
    public string Reason { get; set; } = string.Empty;
}

// ---------- QB Accounts Setup (legacy frmSorolOrQuickBook > frmQBAccountsSetup / frmSorolAccountIntegrationSetup) ----------

/// <summary>Which accounts table a QB Accounts page edits: QuickBooks (QBAccounts) or SOROL (SorolAccounts).</summary>
public enum AccountsSystem
{
    QuickBooks = 0,
    Sorol = 1
}

/// <summary>
/// One account code and its title. Key is the column stem: OtherAccountReceivable, SaleRestaurnt...
/// (the columns are {Key}Code and {Key}Title; SOROL's supplementary duty is SupplimentaryDuty).
/// </summary>
public class AccountCodeDto
{
    public string Key { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
}

public class AccountsSetupDto
{
    public AccountsSystem System { get; set; }

    [Required(ErrorMessage = "Nothing to save.")]
    public List<AccountCodeDto> Accounts { get; set; } = new();
}

/// <summary>The accounts each system's form shows, by group, in the legacy order and wording.</summary>
public static class AccountsLayout
{
    public const int CodeMax = 100;
    public const int TitleMax = 500;

    public record Account(string Key, string Label);
    public record Group(string Name, IReadOnlyList<Account> Accounts);

    private static readonly Group[] Common =
    {
        new("Sales", new Account[]
        {
            new("OtherAccountReceivable", "Accounts Receivable Code"),
            new("SaleRestaurnt", "Sales Restaurant Code"),
            new("SaleBakery", "Sales Bakery Code"),
            new("SaleBeverage", "Sales Beverage Code"),
            new("ServiceCharge", "Service Charge Code"),
            new("VAT", "VAT Code"),
        }),
        new("Purchase", new Account[]
        {
            new("FoodInventory", "Food Inventory (Dr)"),
            new("OtherAccountsPayable", "Accounts Payable (Cr)"),
        }),
        new("COGS", new Account[] { new("COGS", "Cost of Goods Sold (Dr)") }),
        new("Top Up", new Account[]
        {
            new("CardReceivable", "Card Receivable (Dr)"),
            new("CashInHand", "Cash In Hand (Dr)"),
            new("MemberReceivable", "Member Receivable (Cr)"),
            new("ChequeReceiable", "Cheque Receivable (Dr)"),
        }),
        new("Venue Booking", new Account[] { new("VenueCharge", "Venue Charge (Cr)") }),
        new("Event Ticket", new Account[] { new("EventProgram", "Event Program (Cr)") }),
        new("Services Sale", new Account[] { new("ServiceSale", "Service Sale (Cr)") }),
        new("Subscription Fee", new Account[]
        {
            new("Subscription", "Subscription Receivable (Cr)"),
            new("LateFee", "Late Fee (Cr)"),
        }),
    };

    private static readonly Group[] SorolOnly =
    {
        new("Damage", new Account[] { new("Damage", "Damage And Lost (Dr)") }),
        new("Inventory Adjustment", new Account[] { new("InventoryAdjustment", "Inventory Adjustment (Dr)") }),
        new("Supplementary Duty", new Account[] { new("SupplimentaryDuty", "Supplementary Duty (SD)") }),
    };

    public static IReadOnlyList<Group> For(AccountsSystem system) =>
        system == AccountsSystem.Sorol ? Common.Concat(SorolOnly).ToList() : Common;

    public static string Table(AccountsSystem system) => system == AccountsSystem.Sorol ? "SorolAccounts" : "QBAccounts";
}

/// <summary>A group of accounts as the page shows it.</summary>
public class AccountGroupDto
{
    public string Name { get; set; } = string.Empty;
    public List<AccountFieldDto> Accounts { get; set; } = new();
}

public class AccountFieldDto
{
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
}

public class AccountsSetupResponse
{
    public AccountsSystem System { get; set; }
    public List<AccountGroupDto> Groups { get; set; } = new();
    public int CodeMax { get; set; } = AccountsLayout.CodeMax;
    public int TitleMax { get; set; } = AccountsLayout.TitleMax;
}
