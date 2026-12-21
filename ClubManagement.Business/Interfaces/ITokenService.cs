using ClubManagement.Models.Entities;

namespace ClubManagement.Business.Interfaces;

public interface ITokenService
{
    (string Token, DateTime ExpiresAt) CreateToken(LoginUser user, string module);
}
