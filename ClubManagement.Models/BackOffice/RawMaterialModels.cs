using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackOffice;

// ---------- Raw Material Group (legacy RawMeterialGroupManagement, table RawMeterialGroup) ----------

public class RawMaterialGroupDto
{
    /// <summary>RawMeterialGroup.ID: what RawMeterial.GroupID refers to.</summary>
    public int Id { get; set; }

    /// <summary>RawMeterialGroup.GroupID, the code legacy shows ("001", "002"...).</summary>
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>Raw materials in the group (a group in use can't be deleted).</summary>
    public int RawMaterialCount { get; set; }
}

/// <summary>No Id adds a group; an Id updates it. GroupName is nvarchar(50).</summary>
public class SaveRawMaterialGroupRequest
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Enter Group Name first....")]
    [MaxLength(50, ErrorMessage = "Group name can be at most 50 characters.")]
    public string Name { get; set; } = string.Empty;
}

// ---------- Raw Material (legacy FrmRawMeterialEntry, table RawMeterial) ----------

public class RawMaterialDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public int UnitTypeId { get; set; }
    public string UnitName { get; set; } = string.Empty;

    /// <summary>RawMeterial.CPU as stored.</summary>
    public decimal Cpu { get; set; }

    /// <summary>
    /// CPU of the latest receiving (RawMaterialReceiving by RecDT); null when never received.
    /// Legacy fills the form's cost with it when a row is opened for editing.
    /// </summary>
    public decimal? LastPurchaseCpu { get; set; }
    public decimal Rol { get; set; }
    public decimal RecipeCpu { get; set; }
    public int RecipeUnitTypeId { get; set; }
    public string RecipeUnitName { get; set; } = string.Empty;
    public decimal ConversionRate { get; set; }
}

public class RawMaterialsResponse
{
    /// <summary>In ID order, as legacy.</summary>
    public List<RawMaterialDto> RawMaterials { get; set; } = new();
    public List<SetupOptionDto> Groups { get; set; } = new();
    public List<SetupOptionDto> Units { get; set; } = new();
}

/// <summary>
/// No Id adds a raw material; an Id updates it. Recipe CPU is not sent: the API works it out as
/// CPU / conversion rate, as legacy's form did. The conversion rate is only read when adding
/// (legacy locks it once saved, since recipes and stock are kept in recipe units).
/// </summary>
public class SaveRawMaterialRequest
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Group is required")]
    [Range(1, int.MaxValue, ErrorMessage = "Group is required")]
    public int? GroupId { get; set; }

    [Required(ErrorMessage = "Unit is required")]
    [Range(1, int.MaxValue, ErrorMessage = "Unit is required")]
    public int? UnitTypeId { get; set; }

    [Required(ErrorMessage = "Name is required")]
    [MaxLength(80, ErrorMessage = "Name can be at most 80 characters.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Reorder level is required")]
    [Range(typeof(decimal), "0", RawMaterialRules.AmountMaxText, ErrorMessage = "Reorder level must be from 0 to 10,000,000.")]
    public decimal? Rol { get; set; }

    [Required(ErrorMessage = "Cost per unit is required")]
    [Range(typeof(decimal), "0", RawMaterialRules.AmountMaxText, ErrorMessage = "Cost per unit must be from 0 to 10,000,000.")]
    public decimal? Cpu { get; set; }

    [Range(typeof(decimal), "0", RawMaterialRules.ConversionRateMaxText, ErrorMessage = "Conversion rate must be from 0 to 1,000,000.")]
    public decimal? ConversionRate { get; set; }

    [Required(ErrorMessage = "Receipe Unit is required")]
    [Range(1, int.MaxValue, ErrorMessage = "Receipe Unit is required")]
    public int? RecipeUnitTypeId { get; set; }
}

/// <summary>Limits the API and the page share (the page repeats them in raw-material.component.ts).</summary>
public static class RawMaterialRules
{
    /// <summary>Highest CPU and ROL (money columns; the largest stored today is 45,000).</summary>
    public const decimal AmountMax = 10_000_000m;
    public const string AmountMaxText = "10000000";

    /// <summary>Highest conversion rate (the largest stored today is 20,000).</summary>
    public const decimal ConversionRateMax = 1_000_000m;
    public const string ConversionRateMaxText = "1000000";

    /// <summary>Money columns keep 4 decimals.</summary>
    public const int Decimals = 4;

    /// <summary>Recipe CPU as legacy's form worked it out (CPU / conversion rate), kept to the money column's 4 decimals.</summary>
    public static decimal RecipeCpu(decimal cpu, decimal conversionRate) =>
        conversionRate > 0 ? decimal.Round(cpu / conversionRate, Decimals, MidpointRounding.AwayFromZero) : 0m;
}

public enum RawMaterialSaveStatus
{
    Saved = 0,
    NameExists = 1,
    NotFound = 2,
    GroupNotFound = 3,
    UnitNotFound = 4,
    RecipeUnitNotFound = 5
}
