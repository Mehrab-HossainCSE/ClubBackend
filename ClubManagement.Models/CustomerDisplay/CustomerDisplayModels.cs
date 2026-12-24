namespace ClubManagement.Models.CustomerDisplay;

// ---------- Customer Display (legacy Back Office/CustomerDisplay/frmCustomerDisplayNew, KOTProcessingRepository.SelectAll()) ----------

public class CustomerDisplayResponse
{
    /// <summary>Today's open orders, ordered by KOT as legacy.</summary>
    public List<CustomerDisplayOrderDto> Orders { get; set; } = new();
    /// <summary>Server time of this read.</summary>
    public DateTime LoadedAt { get; set; }
}

/// <summary>One row of the legacy grid: OrderId, Name, MN No., Table No, Area, Order Time, Status.</summary>
public class CustomerDisplayOrderDto
{
    public string Kot { get; set; } = string.Empty;
    /// <summary>Last 4 digits of the KOT without leading zeros, as legacy shows it.</summary>
    public string KotNumber { get; set; } = string.Empty;
    /// <summary>KOTProcessing.KOTStatus: NEW, PROCESSING or COMPLETE.</summary>
    public string Status { get; set; } = string.Empty;
    /// <summary>Legacy wording: Order Received, Being Prepared, Ready to Serve.</summary>
    public string StatusText { get; set; } = string.Empty;
    public string MemberName { get; set; } = string.Empty;
    public string MembershipNo { get; set; } = string.Empty;
    public string TableNo { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
    /// <summary>SSummary.SaleDT, shown as a short time.</summary>
    public DateTime? OrderTime { get; set; }
}

/// <summary>Row read by CustomerDisplayRepository.</summary>
public class CustomerDisplayRow
{
    public string Kot { get; set; } = string.Empty;
    public string? KotStatus { get; set; }
    public string? Invoice { get; set; }
    public string? Area { get; set; }
    public string? TblNo { get; set; }
    public DateTime? SaleDT { get; set; }
    public string? MembershipNo { get; set; }
    public string? CusName { get; set; }
}
