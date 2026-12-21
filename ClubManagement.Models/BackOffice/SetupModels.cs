using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackOffice;

// ---------- Software Configuration (legacy FrmGlobalSetup) ----------

/// <summary>
/// The fields FrmGlobalSetup shows (SoftwareConfiguration, a single row).
/// The form's hidden settings (modifier, take-away charge, KOT, draft invoice, cooking instruction,
/// IsHHEnable) are not part of it and are never written by the web.
/// Lengths are the column sizes.
/// </summary>
public class SoftwareConfigurationDto
{
    /// <summary>Now Serving display time in minutes (numeric(18,0)). Empty is saved as 1, as legacy.</summary>
    [Range(0, 999, ErrorMessage = "Now serving display time must be a whole number of minutes from 0 to 999.")]
    public int? NowServingDisplayTime { get; set; }

    /// <summary>WithOutStockSale: '1' / '0'.</summary>
    public bool AllowWithoutStockSale { get; set; }

    /// <summary>DisableHold: 'Y' / 'N'.</summary>
    public bool DisableHold { get; set; }

    /// <summary>HH_Start, time of day as HH:mm or HH:mm:ss.</summary>
    [Required(ErrorMessage = "Enter the happy hour start time.")]
    [RegularExpression(TimeOfDay.Pattern, ErrorMessage = "Happy hour start must be a time such as 13:00.")]
    public string HappyHourStart { get; set; } = string.Empty;

    /// <summary>HH_End, time of day as HH:mm or HH:mm:ss.</summary>
    [Required(ErrorMessage = "Enter the happy hour end time.")]
    [RegularExpression(TimeOfDay.Pattern, ErrorMessage = "Happy hour end must be a time such as 14:00.")]
    public string HappyHourEnd { get; set; } = string.Empty;

    // QuickBooks account codes (code id nvarchar(50), title nvarchar(350)).
    [MaxLength(50, ErrorMessage = "Cash code id can be at most 50 characters.")]
    public string CashCodeId { get; set; } = string.Empty;
    [MaxLength(350, ErrorMessage = "Cash code title can be at most 350 characters.")]
    public string CashCodeName { get; set; } = string.Empty;

    [MaxLength(50, ErrorMessage = "Credit card code id can be at most 50 characters.")]
    public string CreditCardCodeId { get; set; } = string.Empty;
    [MaxLength(350, ErrorMessage = "Credit card code title can be at most 350 characters.")]
    public string CreditCardCodeName { get; set; } = string.Empty;

    [MaxLength(50, ErrorMessage = "Unearned revenue code id can be at most 50 characters.")]
    public string UnEarnedRevenueCode { get; set; } = string.Empty;
    [MaxLength(350, ErrorMessage = "Unearned revenue code title can be at most 350 characters.")]
    public string UnEarnedRevenueName { get; set; } = string.Empty;

    [MaxLength(50, ErrorMessage = "Sales code id can be at most 50 characters.")]
    public string SalesCodeId { get; set; } = string.Empty;
    [MaxLength(350, ErrorMessage = "Sales code title can be at most 350 characters.")]
    public string SalesCodeName { get; set; } = string.Empty;

    [MaxLength(50, ErrorMessage = "Cheque code id can be at most 50 characters.")]
    public string CheuqeCodeId { get; set; } = string.Empty;
    [MaxLength(350, ErrorMessage = "Cheque code title can be at most 350 characters.")]
    public string CheuqeCodeName { get; set; } = string.Empty;

    [MaxLength(50, ErrorMessage = "Coupon code id can be at most 50 characters.")]
    public string CouponCodeId { get; set; } = string.Empty;
    [MaxLength(350, ErrorMessage = "Coupon code title can be at most 350 characters.")]
    public string CouponCodeTitle { get; set; } = string.Empty;

    [MaxLength(50, ErrorMessage = "Contribution code id can be at most 50 characters.")]
    public string ContributionCodeId { get; set; } = string.Empty;
    [MaxLength(350, ErrorMessage = "Contribution code title can be at most 350 characters.")]
    public string ContributionCodeName { get; set; } = string.Empty;

    [MaxLength(50, ErrorMessage = "Complementary code id can be at most 50 characters.")]
    public string ComplementaryCode { get; set; } = string.Empty;
    [MaxLength(350, ErrorMessage = "Complementary code title can be at most 350 characters.")]
    public string ComplementaryTitle { get; set; } = string.Empty;

    [MaxLength(50, ErrorMessage = "Non rev. sales code id can be at most 50 characters.")]
    public string NonRevSalesCode { get; set; } = string.Empty;
    [MaxLength(350, ErrorMessage = "Non rev. sales code title can be at most 350 characters.")]
    public string NonRevSalesTitle { get; set; } = string.Empty;

    [MaxLength(50, ErrorMessage = "Service code id can be at most 50 characters.")]
    public string ServiceCode { get; set; } = string.Empty;
    [MaxLength(350, ErrorMessage = "Service code title can be at most 350 characters.")]
    public string ServiceTitle { get; set; } = string.Empty;
}

/// <summary>The row as read, before it is turned into the DTO.</summary>
public class SoftwareConfigurationRow
{
    public decimal? NowServingDisplayTime { get; set; }
    public string? WithOutStockSale { get; set; }
    public string? DisableHold { get; set; }
    public DateTime? HH_Start { get; set; }
    public DateTime? HH_End { get; set; }
    public string? CashCodeId { get; set; }
    public string? CashCodeName { get; set; }
    public string? CreditCardCodeId { get; set; }
    public string? CreditCardCodeName { get; set; }
    public string? UnEarnedRevenueCode { get; set; }
    public string? UnEarnedRevenueName { get; set; }
    public string? SalesCodeId { get; set; }
    public string? SalesCodeName { get; set; }
    public string? CheuqeCodeId { get; set; }
    public string? CheuqeCodeName { get; set; }
    public string? CouponCodeId { get; set; }
    public string? CouponCodeTitle { get; set; }
    public string? ContributionCodeId { get; set; }
    public string? ContributionCodeName { get; set; }
    public string? ComplementaryCode { get; set; }
    public string? ComplementaryTitle { get; set; }
    public string? NonRevSalesCode { get; set; }
    public string? NonRevSalesTitle { get; set; }
    public string? ServiceCode { get; set; }
    public string? ServiceTitle { get; set; }
}

/// <summary>A time of day as the web sends it: HH:mm or HH:mm:ss, 24-hour.</summary>
public static class TimeOfDay
{
    public const string Pattern = @"^([01]\d|2[0-3]):[0-5]\d(:[0-5]\d)?$";

    public static bool TryParse(string? value, out TimeSpan time)
    {
        time = default;
        return value is not null
               && System.Text.RegularExpressions.Regex.IsMatch(value, Pattern)
               && TimeSpan.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out time);
    }

    public static string Format(DateTime? value) => (value?.TimeOfDay ?? TimeSpan.Zero).ToString(@"hh\:mm\:ss");
}

// ---------- Counter Management (legacy FrmCounterManagement) ----------

/// <summary>A row of CounterList as the list shows it.</summary>
public class CounterDto
{
    public string CounterId { get; set; } = string.Empty;
    public string MacAddress { get; set; } = string.Empty;
    public int? InvoicePrintCopy { get; set; }
}

public class CountersResponse
{
    public List<CounterDto> Counters { get; set; } = new();

    /// <summary>The id the next new counter gets (legacy: Max(SL) + 1, three digits); the save decides it again.</summary>
    public string NextCounterId { get; set; } = string.Empty;
}

/// <summary>Save a counter: no CounterId adds one, a CounterId updates it.</summary>
public class SaveCounterRequest
{
    [MaxLength(20, ErrorMessage = "Counter ID can be at most 20 characters.")]
    public string? CounterId { get; set; }

    /// <summary>12 hexadecimal characters; ':', '-' and spaces are removed first.</summary>
    [Required(ErrorMessage = "Enter the MAC address.")]
    [MaxLength(20, ErrorMessage = "MAC Address Must be 12 Characters long (0-9, A-F).")]
    public string MacAddress { get; set; } = string.Empty;

    /// <summary>Empty is saved as 1, as legacy.</summary>
    [Range(1, 100, ErrorMessage = "Invoice print copies must be a whole number from 1 to 100.")]
    public int? InvoicePrintCopy { get; set; }
}

public enum CounterSaveStatus
{
    Saved = 0,
    MacExists = 1,
    CounterIdExists = 2,
    NotFound = 3
}

// ---------- Kitchen Management (legacy DepartmentManagement, table Department) ----------

public class KitchenDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string PrinterName { get; set; } = string.Empty;
}

public class KitchensResponse
{
    public List<KitchenDto> Kitchens { get; set; } = new();

    /// <summary>Printer names already in use (kitchens and areas), offered as suggestions.</summary>
    public List<string> PrinterNames { get; set; } = new();

    /// <summary>UsersSM.isDeletePermission = 'Y' (or the dev super user): the Delete button shows, as legacy.</summary>
    public bool CanDelete { get; set; }
}

/// <summary>No Id adds a kitchen; an Id updates it.</summary>
public class SaveKitchenRequest
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Kitchen Name is required...")]
    [MaxLength(80, ErrorMessage = "Kitchen name can be at most 80 characters.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Printer name is required...")]
    [MaxLength(255, ErrorMessage = "Printer name can be at most 255 characters.")]
    public string PrinterName { get; set; } = string.Empty;
}

/// <summary>What still refers to a record, e.g. ("items", 12).</summary>
public record UsageCount(string Label, int Count);

/// <summary>Outcome of a setup save that checks a unique name and the row's existence.</summary>
public enum SetupSaveStatus
{
    Saved = 0,
    NameExists = 1,
    NotFound = 2
}

/// <summary>Delete one setup record by its numeric id.</summary>
public class DeleteByIdRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "No data for delete")]
    public int Id { get; set; }
}

// ---------- VAT Setup (legacy FrmVATSetup, GlobalSetup.VATPrcnt) ----------

public class VatSetupDto
{
    /// <summary>GlobalSetup.VATPrcnt (money): 0 to 100, at most 4 decimals.</summary>
    [Required(ErrorMessage = "Enter the VAT percent.")]
    [Range(typeof(decimal), "0", "100", ErrorMessage = "VAT percent must be from 0 to 100.")]
    public decimal? VatPercent { get; set; }
}

// ---------- Printer Setup (legacy PrinterManagement: Area.PrinterName) ----------

public class AreaPrinterDto
{
    public int AreaId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string PrinterName { get; set; } = string.Empty;
}

public class PrinterSetupResponse
{
    /// <summary>Every area, in AreaId order (legacy showed the first three).</summary>
    public List<AreaPrinterDto> Areas { get; set; } = new();
    public List<string> PrinterNames { get; set; } = new();
}

public class AreaPrinterRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Reload the page and try again.")]
    public int AreaId { get; set; }

    [Required(ErrorMessage = "Please Select Printer Name")]
    [MaxLength(500, ErrorMessage = "Printer name can be at most 500 characters.")]
    public string PrinterName { get; set; } = string.Empty;
}

public class SavePrinterSetupRequest
{
    [Required(ErrorMessage = "Nothing to save.")]
    public List<AreaPrinterRequest> Areas { get; set; } = new();
}

// ---------- Unit Type (legacy UnitTypeManagement, table UnitType) ----------

public class UnitTypeDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

/// <summary>No Id adds a unit; an Id updates it.</summary>
public class SaveUnitTypeRequest
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Enter Unit Name first....")]
    [MaxLength(50, ErrorMessage = "Unit name can be at most 50 characters.")]
    public string Name { get; set; } = string.Empty;
}

// ---------- Credit Card Management (legacy CreditCardManagement) and Bank Management (legacy BankManagement) ----------

public class CreditCardDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal BankCommission { get; set; }
    public string AccBankCode { get; set; } = string.Empty;
    public string CommissionCode { get; set; } = string.Empty;
}

/// <summary>No Id adds a card; an Id updates it. Lengths are CreditCardList's column sizes.</summary>
public class SaveCreditCardRequest
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Please, Input a card name.")]
    [MaxLength(150, ErrorMessage = "Card name can be at most 150 characters.")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Empty is saved as 0, as legacy's empty text became 0.</summary>
    [Range(typeof(decimal), "0", "100", ErrorMessage = "Bank commission must be from 0 to 100.")]
    public decimal? BankCommission { get; set; }

    [MaxLength(10, ErrorMessage = "Bank code can be at most 10 characters.")]
    public string? AccBankCode { get; set; }

    [MaxLength(10, ErrorMessage = "Commission code can be at most 10 characters.")]
    public string? CommissionCode { get; set; }
}

public class BankDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string CommissionCode { get; set; } = string.Empty;
    public decimal BankCommission { get; set; }
}

/// <summary>No Id adds a bank; an Id updates it. Lengths are BANKLIST's column sizes.</summary>
public class SaveBankRequest
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Please, Input a bank name.")]
    [MaxLength(50, ErrorMessage = "Bank name can be at most 50 characters.")]
    public string Name { get; set; } = string.Empty;

    [MaxLength(50, ErrorMessage = "Commission code can be at most 50 characters.")]
    public string? CommissionCode { get; set; }

    /// <summary>Empty is saved as 0.</summary>
    [Range(typeof(decimal), "0", "100", ErrorMessage = "Commission rate must be from 0 to 100.")]
    public decimal? BankCommission { get; set; }
}

// ---------- Waiter Setup (legacy frmWaiterSetup, table WaiterSetup) ----------

/// <summary>A waiter as the page shows it. The password never leaves the server; HasPassword says whether one is stored.</summary>
public class WaiterDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string LogInName { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public bool IsVoidPermission { get; set; }
    public bool IsReprintPermission { get; set; }
    public bool HasPassword { get; set; }
}

public class WaitersResponse
{
    public List<WaiterDto> Waiters { get; set; } = new();

    /// <summary>UsersSM.isDeletePermission = 'Y' (legacy shows Delete only then).</summary>
    public bool CanDelete { get; set; }
}

/// <summary>
/// No Id adds a waiter; an Id updates it. Lengths are WaiterSetup's column sizes.
/// On update an empty Password keeps the stored one.
/// </summary>
public class SaveWaiterRequest
{
    [MaxLength(4, ErrorMessage = "This waiter was not found. Reload the page and try again.")]
    public string? Id { get; set; }

    [Required(ErrorMessage = "Enter Waiter LogIn Name")]
    [MaxLength(50, ErrorMessage = "Login name can be at most 50 characters.")]
    public string LogInName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter Waiter Name")]
    [MaxLength(250, ErrorMessage = "Waiter name can be at most 250 characters.")]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500, ErrorMessage = "Address can be at most 500 characters.")]
    public string? Address { get; set; }

    [MaxLength(50, ErrorMessage = "Phone can be at most 50 characters.")]
    public string? Phone { get; set; }

    [MaxLength(255, ErrorMessage = "Password can be at most 255 characters.")]
    public string? Password { get; set; }

    [MaxLength(255, ErrorMessage = "Password can be at most 255 characters.")]
    public string? ConfirmPassword { get; set; }

    public bool IsActive { get; set; }
    public bool IsVoidPermission { get; set; }
    public bool IsReprintPermission { get; set; }
}

public class DeleteWaiterRequest
{
    [Required(ErrorMessage = "No data for delete")]
    [MaxLength(4, ErrorMessage = "No data for delete")]
    public string Id { get; set; } = string.Empty;
}

public enum WaiterSaveStatus
{
    Saved = 0,
    NameExists = 1,
    LogInNameExists = 2,
    NotFound = 3,
    PasswordEmpty = 4,
    NoIdLeft = 5
}
