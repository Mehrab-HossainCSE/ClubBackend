using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

/// <summary>User Setup: Back Office users (UsersSM), legacy Settings > User Management.</summary>
public interface IUserSetupService
{
    Task<UserSetupResponse> GetAsync(string currentUserId, bool isSuperUser);
    Task<Result> SaveAsync(SaveSetupUserRequest request, string currentUserId);
    Task<Result> DeleteAsync(string userId, string currentUserId, bool isSuperUser);
}

/// <summary>Change Password: legacy ChangeUserPassword.</summary>
public interface IChangePasswordService
{
    Task<ChangePasswordData> GetAsync(string currentUserId, bool isSuperUser);
    Task<Result> ChangeAsync(ChangePasswordRequest request, string currentUserId, bool isSuperUser);
}

/// <summary>Conference Log Clear: legacy frmConferenceLogClear.</summary>
public interface IConferenceLogService
{
    Task<ConferenceLogResponse> GetAsync(string currentUserId);
    Task<Result> ClearUserAsync(string userId, string currentUserId);
    Task<Result> ClearAllAsync();
    Task<Result> RebuildIndexesAsync();
}
