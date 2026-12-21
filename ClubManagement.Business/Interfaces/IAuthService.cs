using ClubManagement.Business.Services;
using ClubManagement.Models.Requests;

namespace ClubManagement.Business.Interfaces;

public interface IAuthService
{
    Task<LoginResult> LoginAsync(LoginRequest request);
}
