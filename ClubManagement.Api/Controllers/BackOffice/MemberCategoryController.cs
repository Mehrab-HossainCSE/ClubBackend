using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.MemberCategory)]
public class MemberCategoryController : ApiControllerBase
{
    private readonly IMemberCategoryService _categories;

    public MemberCategoryController(IMemberCategoryService categories)
    {
        _categories = categories;
    }

    [HttpGet]
    public async Task<ActionResult<List<MemberCategoryDto>>> Categories() => Ok(await _categories.GetAsync());

    [HttpPost]
    public async Task<IActionResult> Save(SaveMemberCategoryRequest request) =>
        ToAction(await _categories.SaveAsync(request, CurrentUserId));

    [HttpPost]
    public async Task<IActionResult> Delete(DeleteByIdRequest request) =>
        ToAction(await _categories.DeleteAsync(request.Id));

    private IActionResult ToAction(Result result) =>
        result.Succeeded ? Ok(result) : BadRequest(result);
}
