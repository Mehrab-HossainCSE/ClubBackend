using ClubManagement.Api.Filters;
using ClubManagement.Api.Services;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>
/// Back Office > Company Setup: company information (legacy FrmCompanyInformation)
/// and the menu sync from code (BackOfficeMenus) to FB_UserMenu.
/// </summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.CompanySetup)]
public class CompanySetupController : ApiControllerBase
{
    private readonly ICompanySetupService _companySetup;
    private readonly CompanyLogoStorage _logos;

    public CompanySetupController(ICompanySetupService companySetup, CompanyLogoStorage logos)
    {
        _companySetup = companySetup;
        _logos = logos;
    }

    [HttpGet]
    public async Task<ActionResult<CompanyInfoDto>> Company() => Ok(await _companySetup.GetCompanyAsync());

    [HttpPost]
    public async Task<IActionResult> SaveCompany(CompanyInfoDto request) => ToAction(await _companySetup.SaveCompanyAsync(request));

    /// <summary>Saves the logo in wwwroot/uploads/company/ and its path in CompanyInfo.ImageUrl; the old file is deleted.</summary>
    [HttpPost]
    [RequestSizeLimit(CompanyLogoStorage.MaxBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = CompanyLogoStorage.MaxBytes + 64 * 1024)]
    public async Task<IActionResult> UploadLogo(IFormFile? file)
    {
        var (url, problem) = await _logos.SaveAsync(file);
        if (url is null)
        {
            return BadRequest(Result.Fail(problem!));
        }

        var result = await _companySetup.SetLogoAsync(url);
        if (!result.Succeeded)
        {
            _logos.Delete(url);
            return BadRequest(result);
        }
        _logos.Delete(result.Data);
        result.Data = url;
        return Ok(result);
    }

    /// <summary>Clears CompanyInfo.ImageUrl and deletes the logo file.</summary>
    [HttpPost]
    public async Task<IActionResult> RemoveLogo()
    {
        var result = await _companySetup.SetLogoAsync(null);
        if (!result.Succeeded)
        {
            return BadRequest(result);
        }
        _logos.Delete(result.Data);
        result.Data = string.Empty;
        return Ok(result);
    }

    /// <summary>The code menus compared with FB_UserMenu; writes nothing.</summary>
    [HttpGet]
    public async Task<IActionResult> MenuSync() => ToAction(await _companySetup.PreviewMenuSyncAsync());

    /// <summary>Inserts new menus, updates changed ones, deactivates removed ones.</summary>
    [HttpPost]
    public async Task<IActionResult> RunMenuSync() => ToAction(await _companySetup.SyncMenusAsync(CurrentUserId));

    private IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
