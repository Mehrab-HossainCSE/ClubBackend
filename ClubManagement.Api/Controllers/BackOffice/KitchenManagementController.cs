using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Setup > Kitchen Management (legacy DepartmentManagement).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.KitchenManagement)]
public class KitchenManagementController : ApiControllerBase
{
    private readonly IKitchenService _kitchens;

    public KitchenManagementController(IKitchenService kitchens)
    {
        _kitchens = kitchens;
    }

    [HttpGet]
    public async Task<ActionResult<KitchensResponse>> Kitchens() => Ok(await _kitchens.GetAsync(CurrentUserId, CurrentUserIsSuperUser));

    [HttpPost]
    public async Task<IActionResult> Save(SaveKitchenRequest request) => ToAction(await _kitchens.SaveAsync(request, CurrentUserId));

    /// <summary>Only for users with delete permission; refused while anything refers to the kitchen.</summary>
    [HttpPost]
    public async Task<IActionResult> Delete(DeleteByIdRequest request)
    {
        var result = await _kitchens.DeleteAsync(request.Id, CurrentUserId, CurrentUserIsSuperUser);
        if (!result.Succeeded && result.Messages.FirstOrDefault() == "Permission Deny")
        {
            return StatusCode(StatusCodes.Status403Forbidden, result);
        }
        return ToAction(result);
    }

    private IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
