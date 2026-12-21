using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>The Option and Addons pages share these actions; each controller carries its own menu.</summary>
public abstract class OptionAddonControllerBase : SetupControllerBase
{
    private readonly IOptionAddonService _service;
    private readonly OptionAddonKind _kind;

    protected OptionAddonControllerBase(IOptionAddonService service, OptionAddonKind kind)
    {
        _service = service;
        _kind = kind;
    }

    [HttpGet]
    public async Task<ActionResult<OptionAddonsResponse>> Rows() => Ok(await _service.GetAsync(_kind, CurrentUserId, CurrentUserIsSuperUser));

    [HttpPost]
    public async Task<IActionResult> Save(SaveOptionAddonRequest request) => ToAction(await _service.SaveAsync(_kind, request, CurrentUserId));

    /// <summary>Needs the delete permission; refused while anything refers to the record.</summary>
    [HttpPost]
    public async Task<IActionResult> Delete(DeleteOptionAddonRequest request) =>
        ToDeleteAction(await _service.DeleteAsync(_kind, request.Id, CurrentUserId, CurrentUserIsSuperUser));
}

/// <summary>Back Office > Setup > Item Setup > Option (legacy frmOptionsManagement "Options Setup").</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.Option)]
public class OptionSetupController : OptionAddonControllerBase
{
    public OptionSetupController(IOptionAddonService service) : base(service, OptionAddonKind.Option) { }
}

/// <summary>Back Office > Setup > Item Setup > Addons (legacy frmAddonsSetup "Addons Setup").</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.Addons)]
public class AddonsSetupController : OptionAddonControllerBase
{
    public AddonsSetupController(IOptionAddonService service) : base(service, OptionAddonKind.Addon) { }
}
