using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Setup > Raw Material Setup > Raw Material Group (legacy RawMeterialGroupManagement).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.RawMaterialGroup)]
public class RawMaterialGroupController : ApiControllerBase
{
    private readonly IRawMaterialGroupService _groups;

    public RawMaterialGroupController(IRawMaterialGroupService groups)
    {
        _groups = groups;
    }

    [HttpGet]
    public async Task<ActionResult<List<RawMaterialGroupDto>>> Groups() => Ok(await _groups.GetAsync());

    [HttpPost]
    public async Task<IActionResult> Save(SaveRawMaterialGroupRequest request) => ToAction(await _groups.SaveAsync(request));

    /// <summary>Refused while raw materials use the group.</summary>
    [HttpPost]
    public async Task<IActionResult> Delete(DeleteByIdRequest request) => ToAction(await _groups.DeleteAsync(request.Id));

    private IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}

/// <summary>Back Office > Setup > Raw Material Setup > Excel Upload (legacy frmRawMaterialExcelDataUpload).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.RawMaterialExcelUpload)]
public class RawMaterialExcelUploadController : ApiControllerBase
{
    private const string XlsxType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private readonly IRawMaterialExcelService _upload;

    public RawMaterialExcelUploadController(IRawMaterialExcelService upload)
    {
        _upload = upload;
    }

    [HttpGet]
    public async Task<ActionResult<RawMaterialExcelInfoDto>> Info() => Ok(await _upload.GetInfoAsync());

    /// <summary>The sheet to fill in: every raw material with BAL_QTY 0.</summary>
    [HttpGet]
    public async Task<IActionResult> Template()
    {
        var (content, fileName) = await _upload.BuildTemplateAsync(CurrentUserId);
        return File(content, XlsxType, fileName);
    }

    /// <summary>Reads a filled sheet and checks each row; nothing is saved.</summary>
    [HttpPost]
    [RequestSizeLimit(RawMaterialExcelRules.MaxFileBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = RawMaterialExcelRules.MaxFileBytes + 64 * 1024)]
    public async Task<IActionResult> Read(IFormFile? file)
    {
        if (file is null || file.Length == 0)
            return BadRequest(Result.Fail("Choose the Excel file."));
        if (file.Length > RawMaterialExcelRules.MaxFileBytes)
            return BadRequest(Result.Fail("The file can be at most 5 MB."));
        var extension = Path.GetExtension(file.FileName);
        if (!string.Equals(extension, ".xlsx", StringComparison.OrdinalIgnoreCase) && !string.Equals(extension, ".xls", StringComparison.OrdinalIgnoreCase))
            return BadRequest(Result.Fail("Please choose .xls or .xlsx file only."));

        await using var stream = new MemoryStream();
        await file.CopyToAsync(stream);
        stream.Position = 0;
        return ToAction(await _upload.ReadAsync(stream));
    }

    [HttpPost]
    public async Task<IActionResult> Warehouse(PostWarehouseUploadRequest request) => ToAction(await _upload.PostWarehouseAsync(request, CurrentUserId));

    [HttpPost]
    public async Task<IActionResult> Kitchen(PostKitchenUploadRequest request) => ToAction(await _upload.PostKitchenAsync(request, CurrentUserId));

    private IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}

/// <summary>Back Office > Setup > Raw Material Setup > Raw Material (legacy FrmRawMeterialEntry).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.RawMaterial)]
public class RawMaterialController : ApiControllerBase
{
    private readonly IRawMaterialService _rawMaterials;

    public RawMaterialController(IRawMaterialService rawMaterials)
    {
        _rawMaterials = rawMaterials;
    }

    [HttpGet]
    public async Task<ActionResult<RawMaterialsResponse>> RawMaterials() => Ok(await _rawMaterials.GetAsync());

    [HttpPost]
    public async Task<IActionResult> Save(SaveRawMaterialRequest request) => ToAction(await _rawMaterials.SaveAsync(request, CurrentUserId));

    /// <summary>Refused while anything refers to the raw material.</summary>
    [HttpPost]
    public async Task<IActionResult> Delete(DeleteByIdRequest request) => ToAction(await _rawMaterials.DeleteAsync(request.Id));

    private IActionResult ToAction(Result result) => result.Succeeded ? Ok(result) : BadRequest(result);
}
