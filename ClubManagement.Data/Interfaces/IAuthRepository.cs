using ClubManagement.Models.Entities;

namespace ClubManagement.Data.Interfaces;

public interface IAuthRepository
{
    /// <summary>Back office user from UsersSM. Returns null when userid/password do not match.</summary>
    Task<LoginUser?> FindBackOfficeUserAsync(string userId, string passwordHash);

    /// <summary>Active waiter from WaiterSetup. Returns null when login name/password do not match.</summary>
    Task<LoginUser?> FindActiveWaiterAsync(string logInName, string password);
}
