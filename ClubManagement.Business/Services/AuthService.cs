using ClubManagement.Business.Helpers;
using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.Common;
using ClubManagement.Models.Entities;
using ClubManagement.Models.Requests;
using ClubManagement.Models.Responses;
using Microsoft.Extensions.Options;

namespace ClubManagement.Business.Services;

public enum LoginStatus
{
    Success,
    InvalidModule,
    InvalidCredentials,
    ModuleDenied
}

public class LoginResult
{
    public LoginStatus Status { get; set; }
    public string Message { get; set; } = string.Empty;
    public LoginResponse? Response { get; set; }
}

/// <summary>
/// Module access rules (from the legacy application):
///  - Front Office:     active waiter in WaiterSetup (LogInUI).
///  - Back Office:      UsersSM user with up02 = 1 (BackOfficeLogin).
///  - Customer Display: any valid UsersSM user or active waiter (no login in legacy).
/// In Development only, the configured DevSuperUser (not in the database) may sign in to any module.
/// </summary>
public class AuthService : IAuthService
{
    private readonly IAuthRepository _authRepository;
    private readonly ITokenService _tokenService;
    private readonly DevSuperUserSettings _superUser;

    public AuthService(IAuthRepository authRepository, ITokenService tokenService, IOptions<DevSuperUserSettings> superUser)
    {
        _authRepository = authRepository;
        _tokenService = tokenService;
        _superUser = superUser.Value;
    }

    public async Task<LoginResult> LoginAsync(LoginRequest request)
    {
        var module = AppModules.All.FirstOrDefault(m => string.Equals(m, request.Module, StringComparison.OrdinalIgnoreCase));
        if (module == null)
        {
            return new LoginResult { Status = LoginStatus.InvalidModule, Message = "Select a valid module." };
        }

        if (_superUser.Matches(request.UserName, request.Password))
        {
            return Success(new LoginUser
            {
                UserId = _superUser.UserName,
                UserName = _superUser.DisplayName,
                HasBackOfficeAccess = true,
                IsSuperUser = true
            }, module);
        }

        var userName = request.UserName.Trim();
        var backOfficeUser = await _authRepository.FindBackOfficeUserAsync(userName, LegacyPasswordHasher.Hash(request.Password));
        var waiter = await _authRepository.FindActiveWaiterAsync(userName, request.Password);

        if (backOfficeUser == null && waiter == null)
        {
            return new LoginResult { Status = LoginStatus.InvalidCredentials, Message = "Invalid username or password." };
        }

        LoginUser? user = module switch
        {
            AppModules.FrontOffice => waiter,
            AppModules.BackOffice => backOfficeUser is { HasBackOfficeAccess: true } ? backOfficeUser : null,
            _ => backOfficeUser ?? waiter
        };

        if (user == null)
        {
            return new LoginResult
            {
                Status = LoginStatus.ModuleDenied,
                Message = $"You do not have permission to access {AppModules.GetDisplayName(module)}."
            };
        }

        return Success(user, module);
    }

    private LoginResult Success(LoginUser user, string module)
    {
        var (token, expiresAt) = _tokenService.CreateToken(user, module);

        return new LoginResult
        {
            Status = LoginStatus.Success,
            Response = new LoginResponse
            {
                UserId = user.UserId,
                UserName = user.UserName,
                Module = module,
                AccessToken = token,
                ExpiresAt = expiresAt,
                IsSuperUser = user.IsSuperUser
            }
        };
    }
}
