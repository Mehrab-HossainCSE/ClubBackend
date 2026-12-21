using System.IdentityModel.Tokens.Jwt;
using ClubManagement.Models.Common;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers;

[ApiController]
[Route("api/[controller]/[action]")]
public abstract class ApiControllerBase : ControllerBase
{
    protected string CurrentUserId => User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? string.Empty;
    protected string CurrentUserName => User.FindFirst(JwtRegisteredClaimNames.Name)?.Value ?? string.Empty;
    protected string CurrentModule => User.FindFirst(AppModules.ClaimType)?.Value ?? string.Empty;

    /// <summary>Development super user (only issued when DevSuperUser is enabled, i.e. in Development).</summary>
    protected bool CurrentUserIsSuperUser => User.HasClaim(DevSuperUserSettings.ClaimType, "true");
}
