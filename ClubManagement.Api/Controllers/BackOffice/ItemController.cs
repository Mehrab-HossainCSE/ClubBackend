using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Setup > Item Setup > Item (legacy ItemCreateUI "Item Management").</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.Item)]
public class ItemController : SetupControllerBase
{
    private readonly IItemService _items;

    public ItemController(IItemService items)
    {
        _items = items;
    }

    [HttpGet]
    public async Task<ActionResult<ItemsResponse>> Items() => Ok(await _items.GetAsync(CurrentUserId, CurrentUserIsSuperUser));

    [HttpPost]
    public async Task<IActionResult> Save(SaveItemRequest request) => ToAction(await _items.SaveAsync(request, CurrentUserId));

    /// <summary>Needs the delete permission; refused while anything refers to the item.</summary>
    [HttpPost]
    public async Task<IActionResult> Delete(DeleteByIdRequest request) =>
        ToDeleteAction(await _items.DeleteAsync(request.Id, CurrentUserId, CurrentUserIsSuperUser));
}
