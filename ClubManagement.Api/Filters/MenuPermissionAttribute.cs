using System.IdentityModel.Tokens.Jwt;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ClubManagement.Api.Filters;

/// <summary>
/// Allows the endpoint only to a user who may open the Back Office menu (BackOfficeMenus id):
/// it is assigned in UsersSM.WebMenuIds and active in FB_UserMenu, or the user is an admin
/// (UsersSM.isAdminUser = 'Y') or the development super user. Otherwise 403 "Permission Deny".
/// With several ids, any one of them is enough (one page reached from two legacy menus).
/// Checked on every request, so a change in User Management applies at once.
/// Runs after the controller's [Authorize] policy.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public class MenuPermissionAttribute : Attribute, IAsyncAuthorizationFilter, IOrderedFilter
{
    public MenuPermissionAttribute(int menuId, params int[] otherMenuIds)
    {
        MenuIds = new[] { menuId }.Concat(otherMenuIds).Distinct().ToArray();
    }

    public IReadOnlyList<int> MenuIds { get; }

    public int Order => 1;

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            return; // [Authorize] answers 401.
        }

        var userId = user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? string.Empty;
        var isSuperUser = user.HasClaim(DevSuperUserSettings.ClaimType, "true");

        var menus = context.HttpContext.RequestServices.GetRequiredService<IUserMenuService>();
        foreach (var menuId in MenuIds)
        {
            if (await menus.HasMenuAsync(userId, isSuperUser, menuId))
            {
                return;
            }
        }
        context.Result = new ObjectResult(Result.Fail("Permission Deny")) { StatusCode = StatusCodes.Status403Forbidden };
    }
}
