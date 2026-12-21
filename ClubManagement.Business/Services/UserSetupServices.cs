using ClubManagement.Business.Helpers;
using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace ClubManagement.Business.Services;

/// <summary>Password rules shared by User Setup and Change Password.</summary>
public static class UserPasswordRules
{
    /// <summary>The legacy password boxes allow 15 characters.</summary>
    public const int MaxLength = 15;

    /// <summary>
    /// Legacy checks: required (not only spaces), then the two must match. The password is kept exactly as typed,
    /// as the desktop and web sign-in hash it. Only printable ASCII is accepted: the legacy hash reads the text as
    /// ASCII, so any other character would turn into '?' and match other passwords.
    /// </summary>
    public static string? Check(string password, string confirm) => new[]
    {
        password.Trim().Length == 0 ? "Password is Required" : null,
        password.Length > MaxLength ? $"Password can be at most {MaxLength} characters." : null,
        password.Any(c => c < ' ' || c > '~') ? "Password can use English letters, digits, spaces and symbols only." : null,
        password != confirm ? "Password mismatch" : null
    }.FirstOrDefault(p => p is not null);
}

/// <summary>
/// User Setup: legacy Settings > User Management (form UserManagement), with its order of checks and messages.
/// Decisions for the web:
///  - a new user id is 1 to 4 letters or digits (legacy also writes it into Userid2 nvarchar(4), so longer ids failed;
///    every live id is 4 or fewer letters/digits); existing longer ids stay editable;
///  - the user id can't be changed on update (legacy's Update matched on the typed id);
///  - Back Office access (UsersSM.up02) is set here: legacy granted it only from User Permission, which the web's
///    User Management does not do; new users get it on by default;
///  - nobody can delete themselves or take away their own admin rights or Back Office access, and the last admin
///    (isAdminUser 'Y' with Back Office access) is never demoted or deleted, so Back Office can't be locked out;
///  - delete needs UsersSM.isDeletePermission = 'Y' (legacy showed Delete only then); no usage check, as legacy:
///    other tables keep the user id as text.
/// </summary>
public class UserSetupService : IUserSetupService
{
    public const int NewUserIdMaxLength = 4;
    private const string NotFound = "This user was not found. Reload the page and try again.";
    private const string LastAdmin = "This is the only admin who can sign in to Back Office. Make another user an admin first.";

    private readonly IUserSetupRepository _users;
    private readonly IUserPermissionRepository _permissions;
    private readonly IUserMenuRepository _access;

    public UserSetupService(IUserSetupRepository users, IUserPermissionRepository permissions, IUserMenuRepository access)
    {
        _users = users;
        _permissions = permissions;
        _access = access;
    }

    public async Task<UserSetupResponse> GetAsync(string currentUserId, bool isSuperUser) => new()
    {
        Users = await _users.GetUsersAsync(),
        Kitchens = await _users.GetKitchensAsync(),
        CanDelete = await CanDeleteAsync(currentUserId, isSuperUser),
        CurrentUserId = currentUserId
    };

    public async Task<Result> SaveAsync(SaveSetupUserRequest request, string currentUserId)
    {
        var userId = request.UserId?.Trim() ?? string.Empty;
        var userName = request.UserName?.Trim() ?? string.Empty;
        var designation = request.Designation?.Trim() ?? string.Empty;
        var password = request.Password ?? string.Empty;
        var confirm = request.ConfirmPassword ?? string.Empty;
        var isSelf = string.Equals(userId, currentUserId, StringComparison.OrdinalIgnoreCase);

        var problem = new[]
        {
            userId.Length == 0 ? "User Id is Required" : null,
            userName.Length == 0 ? "User Name is Required" : null,
            userName.Length > 40 ? "User name can be at most 40 characters." : null,
            designation.Length > 50 ? "Designation can be at most 50 characters." : null,
        }.FirstOrDefault(p => p is not null);

        if (problem is null && request.IsNew)
        {
            problem = userId.Length > NewUserIdMaxLength ? $"User ID can be at most {NewUserIdMaxLength} characters."
                : !userId.All(char.IsAsciiLetterOrDigit) ? "User ID can use English letters and digits only."
                : UserPasswordRules.Check(password, confirm);
        }
        else if (problem is null)
        {
            problem = password.Length > 0 || confirm.Length > 0 ? "Password is not required for update. Use Change Password."
                : isSelf && !request.HasBackOfficeAccess ? "You can't turn off your own Back Office access."
                : null;
        }
        if (problem is not null)
            return Result.Fail(problem);

        var write = new SetupUserWrite
        {
            UserId = userId,
            UserName = userName,
            Designation = designation,
            // Legacy saves 0 when no kitchen is chosen.
            KitchenId = request.KitchenId ?? 0,
            IsAdmin = request.IsAdmin,
            IsDeletePermission = request.IsDeletePermission,
            HasBackOfficeAccess = request.HasBackOfficeAccess,
            PasswordHash = request.IsNew ? LegacyPasswordHasher.Hash(password) : string.Empty
        };

        if (!request.IsNew && isSelf && !request.IsAdmin && await IsAdminAsync(userId))
            return Result.Fail("You can't remove your own admin rights. Ask another admin to do it.");

        var status = request.IsNew ? await _users.InsertAsync(write) : await _users.UpdateAsync(write);
        return status switch
        {
            UserSaveStatus.Saved => Result.Success(request.IsNew ? "User Creation Successful" : "User Update Successful"),
            UserSaveStatus.UserIdExists => Result.Fail("User ID already exists. Please choose a new User ID."),
            UserSaveStatus.KitchenNotFound => Result.Fail("The selected kitchen no longer exists. Reload the page and choose again."),
            UserSaveStatus.LastAdmin => Result.Fail(LastAdmin),
            _ => Result.Fail(NotFound)
        };
    }

    public async Task<Result> DeleteAsync(string userId, string currentUserId, bool isSuperUser)
    {
        if (!await CanDeleteAsync(currentUserId, isSuperUser))
            return Result.Fail("Permission Deny");

        userId = userId?.Trim() ?? string.Empty;
        if (userId.Length == 0)
            return Result.Fail("No data for delete");
        if (string.Equals(userId, currentUserId, StringComparison.OrdinalIgnoreCase))
            return Result.Fail("You can't delete the user you are signed in as.");

        return await _users.DeleteAsync(userId) switch
        {
            UserSaveStatus.Saved => Result.Success("Data Deleted Successfully"),
            UserSaveStatus.LastAdmin => Result.Fail(LastAdmin),
            _ => Result.Fail(NotFound)
        };
    }

    private async Task<bool> IsAdminAsync(string userId) => (await _access.GetAccessAsync(userId))?.IsAdmin == true;

    private async Task<bool> CanDeleteAsync(string userId, bool isSuperUser) =>
        isSuperUser || await _permissions.HasDeletePermissionAsync(userId);
}

/// <summary>
/// Change Password: legacy ChangeUserPassword. Admins (isAdminUser 'Y', and the development super user) pick any
/// user; everyone else changes only their own password, which the API enforces too. Only [Password] is written,
/// with the legacy hash, as legacy did. No current password is asked, as legacy.
/// </summary>
public class ChangePasswordService : IChangePasswordService
{
    private readonly IChangePasswordRepository _users;
    private readonly IUserMenuRepository _access;

    public ChangePasswordService(IChangePasswordRepository users, IUserMenuRepository access)
    {
        _users = users;
        _access = access;
    }

    public async Task<ChangePasswordData> GetAsync(string currentUserId, bool isSuperUser)
    {
        var canChoose = await CanChooseAsync(currentUserId, isSuperUser);
        var self = await _users.GetUserAsync(currentUserId);
        return new ChangePasswordData
        {
            CanChooseUser = canChoose,
            Users = canChoose ? await _users.GetUsersAsync() : self is null ? new() : new() { self },
            CurrentUserId = self?.UserId ?? string.Empty
        };
    }

    public async Task<Result> ChangeAsync(ChangePasswordRequest request, string currentUserId, bool isSuperUser)
    {
        var userId = request.UserId?.Trim() ?? string.Empty;
        if (userId.Length == 0)
            return Result.Fail("Select a user.");
        if (!string.Equals(userId, currentUserId, StringComparison.OrdinalIgnoreCase) && !await CanChooseAsync(currentUserId, isSuperUser))
            return Result.Fail("Permission Deny");

        var problem = UserPasswordRules.Check(request.Password ?? string.Empty, request.ConfirmPassword ?? string.Empty);
        if (problem is not null)
            return Result.Fail(problem);

        return await _users.UpdatePasswordAsync(userId, LegacyPasswordHasher.Hash(request.Password!))
            ? Result.Success("Password Changed Successfully")
            : Result.Fail("This user was not found. Reload the page and try again.");
    }

    private async Task<bool> CanChooseAsync(string userId, bool isSuperUser) =>
        isSuperUser || (await _access.GetAccessAsync(userId))?.IsAdmin == true;
}

/// <summary>
/// Conference Log Clear: legacy frmConferenceLogClear. Clearing a user deletes their Conference rows (so the desktop
/// lets them sign in again) and their TempSales lines (open desktop orders), in one transaction. The signed-in user
/// is cleared only with Remove All, as legacy. Remove All does not sign the web user out (legacy closed the desktop
/// app because its own sign-in row was gone; web sign-in does not use Conference).
/// </summary>
public class ConferenceLogService : IConferenceLogService
{
    /// <summary>One index rebuild at a time across the whole API.</summary>
    private static readonly SemaphoreSlim RebuildLock = new(1, 1);

    private readonly IConferenceLogRepository _repository;
    private readonly ILogger<ConferenceLogService> _logger;

    public ConferenceLogService(IConferenceLogRepository repository, ILogger<ConferenceLogService> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public async Task<ConferenceLogResponse> GetAsync(string currentUserId)
    {
        var sessions = await _repository.GetSessionsAsync();
        var lines = await _repository.GetOpenOrderLinesAsync();

        var byUser = sessions
            .Where(s => !string.IsNullOrWhiteSpace(s.UserId))
            .GroupBy(s => s.UserId!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToList();
        var names = await _repository.GetNamesAsync(byUser.Select(g => g.Key).ToList());

        return new ConferenceLogResponse
        {
            Logs = byUser
                .Select(g => new ConferenceLogDto
                {
                    UserId = g.Key,
                    UserName = names.GetValueOrDefault(g.Key, string.Empty),
                    Counters = g.Select(s => s.CounterId?.Trim() ?? string.Empty).Where(c => c.Length > 0)
                        .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c).ToList(),
                    Sessions = g.Count(),
                    OpenOrderLines = lines.GetValueOrDefault(g.Key),
                    IsCurrentUser = string.Equals(g.Key, currentUserId, StringComparison.OrdinalIgnoreCase)
                })
                .OrderBy(l => l.UserId, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            BlankSessions = sessions.Count(s => string.IsNullOrWhiteSpace(s.UserId)),
            TotalSessions = sessions.Count,
            TotalOpenOrderLines = lines.Values.Sum()
        };
    }

    public async Task<Result> ClearUserAsync(string userId, string currentUserId)
    {
        userId = userId?.Trim() ?? string.Empty;
        if (userId.Length == 0)
            return Result.Fail("Select a user to clear.");
        if (string.Equals(userId, currentUserId, StringComparison.OrdinalIgnoreCase))
            return Result.Fail("Use Remove All to clear the user you are signed in as.");

        var cleared = await _repository.ClearUserAsync(userId);
        if (cleared.Sessions == 0 && cleared.OpenOrderLines == 0)
            return Result.Fail($"There was nothing left to clear for {userId}; it may have been cleared already.");

        return Result.Success($"Cleared {userId}: {Count(cleared.Sessions, "sign-in")}, {Count(cleared.OpenOrderLines, "open order line")}.");
    }

    public async Task<Result> ClearAllAsync()
    {
        var cleared = await _repository.ClearAllAsync();
        if (cleared.Sessions == 0 && cleared.OpenOrderLines == 0)
            return Result.Fail("There was nothing to clear.");

        return Result.Success($"Cleared {Count(cleared.Sessions, "sign-in")} and {Count(cleared.OpenOrderLines, "open order line")}.");
    }

    public async Task<Result> RebuildIndexesAsync()
    {
        if (!await RebuildLock.WaitAsync(0))
            return Result.Fail("An index rebuild is already running. Try again when it finishes.");
        try
        {
            return await _repository.RebuildIndexesAsync()
                ? Result.Success("Operation Successful")
                : Result.Fail("The index rebuild procedure (sp_IndexRebild) is not in this database.");
        }
        catch (SqlException ex) when (ex.Number == -2)
        {
            _logger.LogWarning(ex, "sp_IndexRebild timed out");
            return Result.Fail("The index rebuild took too long and was stopped. Indexes rebuilt before that are kept; run it again to continue.");
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "sp_IndexRebild failed");
            return Result.Fail("The index rebuild did not finish. Indexes rebuilt before the error are kept. Try again later.");
        }
        finally
        {
            RebuildLock.Release();
        }
    }

    private static string Count(int n, string noun) => $"{n} {noun}{(n == 1 ? "" : "s")}";
}
