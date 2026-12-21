using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackOffice;

// ---------- Supplier Type (legacy SupplierTypeManagement, table SupplierType) ----------

public class SupplierTypeDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>Suppliers of this type (a type in use can't be deleted).</summary>
    public int SupplierCount { get; set; }
}

/// <summary>No Id adds a type; an Id updates it. SupplierTypeName is nvarchar(50).</summary>
public class SaveSupplierTypeRequest
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Supplier Type is required...")]
    [MaxLength(50, ErrorMessage = "Supplier type can be at most 50 characters.")]
    public string Name { get; set; } = string.Empty;
}

// ---------- Supplier Payment Type (legacy SupplierPaymentTypeManagement, table PaymentTypeManagement) ----------

/// <summary>
/// A payment type as the page shows it. The table's accounting columns (BankCommission, ACC_BankCode,
/// CommissionCode) are not on the legacy form and are never written by the web.
/// </summary>
public class SupplierPaymentTypeDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int SupplierCount { get; set; }
}

/// <summary>No Id adds a payment type; an Id updates it. Name is nvarchar(50).</summary>
public class SaveSupplierPaymentTypeRequest
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Payment Type Name is required...")]
    [MaxLength(50, ErrorMessage = "Payment type name can be at most 50 characters.")]
    public string Name { get; set; } = string.Empty;
}

// ---------- Supplier Management (legacy FrmSupplierEntry, tables Supplier + QBVendors) ----------

public class SupplierDto
{
    public int Id { get; set; }
    public int SupplierTypeId { get; set; }
    public string SupplierTypeName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string AccountCode { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string ContactPerson { get; set; } = string.Empty;

    /// <summary>DOE as yyyy-MM-dd; empty when none is stored.</summary>
    public string Doe { get; set; } = string.Empty;
    public int PaymentTypeId { get; set; }
    public string PaymentTypeName { get; set; } = string.Empty;

    /// <summary>QBVendors.VendorName of the row whose CompanyName is the supplier name.</summary>
    public string QbAccountName { get; set; } = string.Empty;
}

public class SetupOptionDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class SuppliersResponse
{
    /// <summary>In name order, as legacy.</summary>
    public List<SupplierDto> Suppliers { get; set; } = new();
    public List<SetupOptionDto> SupplierTypes { get; set; } = new();
    public List<SetupOptionDto> PaymentTypes { get; set; } = new();
}

/// <summary>No Id adds a supplier; an Id updates it. Lengths are Supplier's column sizes.</summary>
public class SaveSupplierRequest
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Supplier Type is required")]
    [Range(1, int.MaxValue, ErrorMessage = "Supplier Type is required")]
    public int? SupplierTypeId { get; set; }

    [Required(ErrorMessage = "Supplier name is required")]
    [MaxLength(80, ErrorMessage = "Supplier name can be at most 80 characters.")]
    public string Name { get; set; } = string.Empty;

    [MaxLength(30, ErrorMessage = "Account code can be at most 30 characters.")]
    public string? AccountCode { get; set; }

    [MaxLength(150, ErrorMessage = "Address can be at most 150 characters.")]
    public string? Address { get; set; }

    [MaxLength(33, ErrorMessage = "Phone can be at most 33 characters.")]
    [RegularExpression(SupplierRules.PhonePattern, ErrorMessage = SupplierRules.PhoneMessage)]
    public string? Phone { get; set; }

    [MaxLength(50, ErrorMessage = "E-mail can be at most 50 characters.")]
    [RegularExpression(SupplierRules.EmailPattern, ErrorMessage = "Invalid Email Address...")]
    public string? Email { get; set; }

    [MaxLength(50, ErrorMessage = "Contact person can be at most 50 characters.")]
    public string? ContactPerson { get; set; }

    /// <summary>yyyy-MM-dd.</summary>
    [Required(ErrorMessage = "Enter the DOE date.")]
    [RegularExpression(@"^\d{4}-\d{2}-\d{2}$", ErrorMessage = "DOE must be a date such as 2024-01-31.")]
    public string Doe { get; set; } = string.Empty;

    [Required(ErrorMessage = "Supplier Payment Type is required")]
    [Range(1, int.MaxValue, ErrorMessage = "Supplier Payment Type is required")]
    public int? PaymentTypeId { get; set; }

    [MaxLength(SupplierRules.QbAccountNameMax, ErrorMessage = "QB account name can be at most 100 characters.")]
    public string? QbAccountName { get; set; }
}

/// <summary>Rules the API and the page share (the page repeats them in supplier-management.component.ts).</summary>
public static class SupplierRules
{
    /// <summary>Digits, spaces and + - ( ) , / only; every phone stored today fits.</summary>
    public const string PhonePattern = @"^[0-9+()\-\s,/]*$";
    public const string PhoneMessage = "Phone can hold digits, spaces and + - ( ) , / only.";

    /// <summary>name@domain.tld; empty is allowed (the field is optional).</summary>
    public const string EmailPattern = @"^$|^[A-Za-z0-9._%+'\-]+@[A-Za-z0-9\-]+(\.[A-Za-z0-9\-]+)*\.[A-Za-z]{2,}$";

    /// <summary>QBVendors.VendorName is nvarchar(max); 100 is QuickBooks Online's display-name limit.</summary>
    public const int QbAccountNameMax = 100;
}

public enum SupplierSaveStatus
{
    Saved = 0,
    NameExists = 1,
    NotFound = 2,
    TypeNotFound = 3,
    PaymentTypeNotFound = 4
}
