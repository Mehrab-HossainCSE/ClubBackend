namespace ClubManagement.Models.FrontOffice;

/// <summary>Area screen data: areas, service types and the signed-in waiter (legacy frmAreaSelection).</summary>
public class AreaSelectionResponse
{
    public string WaiterName { get; set; } = string.Empty;
    public bool CanReprint { get; set; }
    public List<AreaDto> Areas { get; set; } = new();
    public List<ServiceTypeDto> ServiceTypes { get; set; } = new();
}

public class AreaDto
{
    public decimal AreaId { get; set; }
    public string AreaName { get; set; } = string.Empty;
}

public class ServiceTypeDto
{
    public int Id { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public decimal ServiceChargePercent { get; set; }
}

/// <summary>A table with chair occupancy (legacy TableRepositories.SelectByAreaWithChair).</summary>
public class TableDto
{
    public decimal TableId { get; set; }
    public string TableName { get; set; } = string.Empty;
    public int NoOfChair { get; set; }
    public int Booked { get; set; }
    public int Free { get; set; }
}

public class ChairDto
{
    public decimal ChairId { get; set; }
    public string ChairName { get; set; } = string.Empty;
    public bool IsBooked { get; set; }
}

/// <summary>Member found by card or membership number (legacy CustomerRepositories.SelectMemberByCardNo).</summary>
public class MemberDto
{
    public string PrvCusID { get; set; } = string.Empty;
    public string CardNo { get; set; } = string.Empty;
    public string MembershipNo { get; set; } = string.Empty;
    public string CusName { get; set; } = string.Empty;
    public string CusCategory { get; set; } = string.Empty;
    /// <summary>Ledger balance rounded to whole units, as the desktop shows it.</summary>
    public decimal Balance { get; set; }
    /// <summary>Daily limit rounded to whole units; 0 means no limit.</summary>
    public decimal CreditLimit { get; set; }
    public decimal TodaysSale { get; set; }
    public bool HasPhoto { get; set; }
}

public class KitchenDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
