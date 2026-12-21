using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>UsersSM as legacy UserManagement (User Setup) reads and writes it.</summary>
public interface IUserSetupRepository
{
    Task<List<SetupUserDto>> GetUsersAsync();
    Task<List<LookupDto>> GetKitchensAsync();

    /// <summary>Adds the user unless the id is taken (any case) or the kitchen is gone.</summary>
    Task<UserSaveStatus> InsertAsync(SetupUserWrite user);

    /// <summary>Writes name, designation, kitchen, admin, delete permission and Back Office access only.</summary>
    Task<UserSaveStatus> UpdateAsync(SetupUserWrite user);

    Task<UserSaveStatus> DeleteAsync(string userId);
}

/// <summary>UsersSM.Password, as legacy ChangeUserPassword changes it.</summary>
public interface IChangePasswordRepository
{
    Task<List<ChangePasswordUserDto>> GetUsersAsync();
    Task<ChangePasswordUserDto?> GetUserAsync(string userId);

    /// <summary>False when the user does not exist.</summary>
    Task<bool> UpdatePasswordAsync(string userId, string passwordHash);
}

/// <summary>Conference (desktop sign-ins) and TempSales (open desktop order lines), as legacy frmConferenceLogClear clears them.</summary>
public interface IConferenceLogRepository
{
    Task<List<ConferenceRow>> GetSessionsAsync();

    /// <summary>TempSales line count per UserId.</summary>
    Task<Dictionary<string, int>> GetOpenOrderLinesAsync();

    /// <summary>Display names: UsersSM.username by userid, else WaiterSetup.WaiterName by LogInName.</summary>
    Task<Dictionary<string, string>> GetNamesAsync(IReadOnlyCollection<string> userIds);

    /// <summary>Deletes the user's Conference rows and TempSales lines in one transaction.</summary>
    Task<ConferenceClearResult> ClearUserAsync(string userId);

    /// <summary>Deletes every Conference row and every TempSales line in one transaction.</summary>
    Task<ConferenceClearResult> ClearAllAsync();

    /// <summary>EXEC sp_IndexRebild. False when the procedure is not in the database.</summary>
    Task<bool> RebuildIndexesAsync();
}
