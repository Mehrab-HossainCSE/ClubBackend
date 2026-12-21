using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackOffice;

/// <summary>A row of FB_UserMenu.</summary>
public class UserMenuRow
{
    public int MenuId { get; set; }
    public int? ParentId { get; set; }
    public string MenuName { get; set; } = string.Empty;
    public string? MenuGroup { get; set; }
    public string? Route { get; set; }
    public int Serial { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>A menu the signed-in user may open (sidebar).</summary>
public class MyMenuDto
{
    public int MenuId { get; set; }

    /// <summary>The folder that holds this menu in the sidebar tree; null at the top.</summary>
    public int? ParentId { get; set; }
    public string MenuName { get; set; } = string.Empty;
    public string MenuGroup { get; set; } = string.Empty;

    /// <summary>Empty when the page is not built in the web app yet (shown as "coming soon").</summary>
    public string Route { get; set; } = string.Empty;
}

/// <summary>What decides a Back Office user's menus (UsersSM).</summary>
public class UserMenuAccess
{
    public string UserId { get; set; } = string.Empty;
    public string? IsAdminUser { get; set; }
    public string? WebMenuIds { get; set; }

    /// <summary>UsersSM.isAdminUser = 'Y': every menu.</summary>
    public bool IsAdmin => string.Equals(IsAdminUser?.Trim(), "Y", StringComparison.OrdinalIgnoreCase);
}

// ---------- Menu sync (Company Setup) ----------

public static class MenuSyncStatus
{
    public const string New = "New";
    public const string Changed = "Changed";
    public const string UpToDate = "UpToDate";
    public const string Removed = "Removed";
}

/// <summary>One menu compared between code and FB_UserMenu.</summary>
public class MenuSyncItem
{
    public int MenuId { get; set; }
    public int? ParentId { get; set; }
    public string MenuName { get; set; } = string.Empty;
    public string MenuGroup { get; set; } = string.Empty;
    public string Route { get; set; } = string.Empty;
    public int Serial { get; set; }

    /// <summary>New, Changed, UpToDate or Removed (in the table, no longer in code).</summary>
    public string Status { get; set; } = MenuSyncStatus.UpToDate;
}

public class MenuSyncResponse
{
    public List<MenuSyncItem> Items { get; set; } = new();
    public int Inserted { get; set; }
    public int Updated { get; set; }
    public int Deactivated { get; set; }
}

// ---------- User Management ----------

/// <summary>A UsersSM user for the user list (never the password).</summary>
public class BackOfficeUserDto
{
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Designation { get; set; } = string.Empty;
    public bool IsAdmin { get; set; }
    public bool HasBackOfficeAccess { get; set; }

    /// <summary>How many active menus are assigned (UsersSM.WebMenuIds).</summary>
    public int AssignedMenuCount { get; set; }
}

/// <summary>A UsersSM row for the user list, with the assigned ids the count is taken from.</summary>
public class BackOfficeUserRow : BackOfficeUserDto
{
    public string? WebMenuIds { get; set; }
}

public class UserMenusResponse
{
    public BackOfficeUserDto User { get; set; } = new();

    /// <summary>Active menus of FB_UserMenu, in Serial order.</summary>
    public List<UserMenuRow> Menus { get; set; } = new();

    public List<int> AssignedMenuIds { get; set; } = new();
}

public class SaveUserMenusRequest
{
    [Required(ErrorMessage = "Please, Select a user id")]
    [MaxLength(15)]
    public string UserId { get; set; } = string.Empty;

    public List<int> MenuIds { get; set; } = new();
}

// ---------- Company information (legacy FrmCompanyInformation) ----------

public class CompanyInfoDto
{
    [MaxLength(80)]
    public string CompanyName { get; set; } = string.Empty;

    [MaxLength(150)]
    public string CompanyAddress { get; set; } = string.Empty;

    [MaxLength(50)]
    public string VATRegNo { get; set; } = string.Empty;

    [MaxLength(100)]
    public string OwnerInfo { get; set; } = string.Empty;

    [MaxLength(500)]
    public string ImageUrl { get; set; } = string.Empty;
}
