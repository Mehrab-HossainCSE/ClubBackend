using System.ComponentModel.DataAnnotations;

namespace ClubManagement.Models.BackOffice;

// ---------- User Setup (legacy Back Office > Settings > User Management, form UserManagement, table UsersSM) ----------

/// <summary>A UsersSM user as User Setup lists it. The password is never sent.</summary>
public class SetupUserDto
{
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Designation { get; set; } = string.Empty;
    /// <summary>Department.ID, or null when none is chosen (legacy stores 0, -1 or NULL).</summary>
    public int? KitchenId { get; set; }
    public string KitchenName { get; set; } = string.Empty;
    public bool IsAdmin { get; set; }
    public bool IsDeletePermission { get; set; }
    /// <summary>UsersSM.up02: the user may sign in to Back Office.</summary>
    public bool HasBackOfficeAccess { get; set; }
}

public class UserSetupResponse
{
    public List<SetupUserDto> Users { get; set; } = new();
    public List<LookupDto> Kitchens { get; set; } = new();
    /// <summary>The signed-in user may delete (UsersSM.isDeletePermission = 'Y').</summary>
    public bool CanDelete { get; set; }
    /// <summary>The signed-in user's id, so the page can hide Delete on their own row.</summary>
    public string CurrentUserId { get; set; } = string.Empty;
}

public class LookupDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

/// <summary>
/// IsNew adds a user (legacy Save); otherwise the user with UserId is updated (legacy Update).
/// Lengths: UsersSM column sizes; a new user id is at most 4 characters because legacy also writes it into
/// Userid2 nvarchar(4). Passwords: at most 15 characters, as the legacy text boxes.
/// </summary>
public class SaveSetupUserRequest
{
    public bool IsNew { get; set; }

    [Required(ErrorMessage = "User Id is Required")]
    [MaxLength(15, ErrorMessage = "User ID is too long.")]
    public string UserId { get; set; } = string.Empty;

    [Required(ErrorMessage = "User Name is Required")]
    [MaxLength(40, ErrorMessage = "User name can be at most 40 characters.")]
    public string UserName { get; set; } = string.Empty;

    [MaxLength(50, ErrorMessage = "Designation can be at most 50 characters.")]
    public string? Designation { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Select a kitchen from the list.")]
    public int? KitchenId { get; set; }

    [MaxLength(15, ErrorMessage = "Password can be at most 15 characters.")]
    public string? Password { get; set; }

    [MaxLength(15, ErrorMessage = "Password can be at most 15 characters.")]
    public string? ConfirmPassword { get; set; }

    public bool IsAdmin { get; set; }
    public bool IsDeletePermission { get; set; }
    public bool HasBackOfficeAccess { get; set; }
}

public class DeleteSetupUserRequest
{
    [Required(ErrorMessage = "No data for delete")]
    [MaxLength(15, ErrorMessage = "No data for delete")]
    public string UserId { get; set; } = string.Empty;
}

/// <summary>Values the repository writes; the password already hashed.</summary>
public class SetupUserWrite
{
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Designation { get; set; } = string.Empty;
    public int KitchenId { get; set; }
    public bool IsAdmin { get; set; }
    public bool IsDeletePermission { get; set; }
    public bool HasBackOfficeAccess { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
}

public enum UserSaveStatus
{
    Saved = 0,
    UserIdExists = 1,
    NotFound = 2,
    /// <summary>The change would leave no admin who can sign in to Back Office.</summary>
    LastAdmin = 3,
    KitchenNotFound = 4
}

// ---------- Change Password (legacy ChangeUserPassword) ----------

public class ChangePasswordUserDto
{
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Designation { get; set; } = string.Empty;
}

public class ChangePasswordData
{
    /// <summary>Admins (and the development super user) pick any user; others change only their own password.</summary>
    public bool CanChooseUser { get; set; }
    public List<ChangePasswordUserDto> Users { get; set; } = new();
    /// <summary>The user the form opens with: the signed-in user, when they are in UsersSM.</summary>
    public string CurrentUserId { get; set; } = string.Empty;
}

public class ChangePasswordRequest
{
    [Required(ErrorMessage = "Select a user.")]
    [MaxLength(15, ErrorMessage = "Select a user from the list.")]
    public string UserId { get; set; } = string.Empty;

    [MaxLength(15, ErrorMessage = "Password can be at most 15 characters.")]
    public string? Password { get; set; }

    [MaxLength(15, ErrorMessage = "Password can be at most 15 characters.")]
    public string? ConfirmPassword { get; set; }
}

// ---------- Conference Log Clear (legacy frmConferenceLogClear, tables Conference and TempSales) ----------

/// <summary>One user's desktop sign-ins (Conference rows), with their open desktop order lines (TempSales).</summary>
public class ConferenceLogDto
{
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public List<string> Counters { get; set; } = new();
    public int Sessions { get; set; }
    public int OpenOrderLines { get; set; }
    /// <summary>The signed-in user: legacy clears them only with Remove All.</summary>
    public bool IsCurrentUser { get; set; }
}

public class ConferenceLogResponse
{
    public List<ConferenceLogDto> Logs { get; set; } = new();
    /// <summary>Conference rows with no user id; only Remove All clears them.</summary>
    public int BlankSessions { get; set; }
    public int TotalSessions { get; set; }
    /// <summary>Every TempSales line, also of users with no Conference row (Remove All clears them all).</summary>
    public int TotalOpenOrderLines { get; set; }
}

/// <summary>Raw Conference row as read.</summary>
public class ConferenceRow
{
    public string? UserId { get; set; }
    public string? CounterId { get; set; }
}

public class ClearConferenceRequest
{
    [Required(ErrorMessage = "Select a user to clear.")]
    [MaxLength(10, ErrorMessage = "Select a user from the list.")]
    public string UserId { get; set; } = string.Empty;
}

public class ConferenceClearResult
{
    public int Sessions { get; set; }
    public int OpenOrderLines { get; set; }
}
