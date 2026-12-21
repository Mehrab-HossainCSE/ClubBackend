using ClubManagement.Business.Interfaces;
using ClubManagement.Business.Services;
using ClubManagement.Models.Requests;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers;

public class AuthsController : ApiControllerBase
{
    private readonly IAuthService _authService;

    public AuthsController(IAuthService authService)
    {
        _authService = authService;
    }

    /// <summary>
    /// Checks username/password and the user's permission for the selected module.
    /// 200 with a module-scoped token, 400 bad module, 401 bad credentials, 403 no module permission.
    /// </summary>
    [HttpPost]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Result), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Result), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Result), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Authenticate(LoginRequest request)
    {
        var result = await _authService.LoginAsync(request);

        return result.Status switch
        {
            LoginStatus.Success => Ok(result.Response),
            LoginStatus.InvalidModule => BadRequest(Result.Fail(result.Message)),
            LoginStatus.InvalidCredentials => Unauthorized(Result.Fail(result.Message)),
            _ => StatusCode(StatusCodes.Status403Forbidden, Result.Fail(result.Message))
        };
    }
}
