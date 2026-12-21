using ClubManagement.Api.Filters;
using ClubManagement.Business.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubManagement.Api.Controllers.BackOffice;

/// <summary>Back Office > Setup > Item Setup > Items Options (legacy frmItemsOptionsSetup).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.ItemsOptions)]
public class ItemsOptionsController : SetupControllerBase
{
    private readonly IItemsOptionsService _service;

    public ItemsOptionsController(IItemsOptionsService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<ItemsOptionsSetupResponse>> Setup() => Ok(await _service.GetSetupAsync(CurrentUserId, CurrentUserIsSuperUser));

    /// <summary>The item's option groups with their options.</summary>
    [HttpGet]
    public async Task<IActionResult> Groups(string? itemId) => ToAction(await _service.GetGroupsAsync(itemId));

    [HttpPost]
    public async Task<IActionResult> Save(SaveItemOptionGroupRequest request) => ToAction(await _service.SaveAsync(request, CurrentUserId));

    /// <summary>Needs the delete permission; refused while sales name the group.</summary>
    [HttpPost]
    public async Task<IActionResult> Delete(DeleteItemOptionGroupRequest request) =>
        ToDeleteAction(await _service.DeleteAsync(request, CurrentUserId, CurrentUserIsSuperUser));
}

/// <summary>Back Office > Setup > Item Setup > Non Saleble Item (legacy frmNonSalebleInventory).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.NonSalebleItem)]
public class NonSalebleItemController : SetupControllerBase
{
    private readonly INonSalebleItemService _items;

    public NonSalebleItemController(INonSalebleItemService items)
    {
        _items = items;
    }

    [HttpGet]
    public async Task<ActionResult<NonSalebleItemsResponse>> Items() => Ok(await _items.GetAsync(CurrentUserId, CurrentUserIsSuperUser));

    [HttpPost]
    public async Task<IActionResult> Save(SaveNonSalebleItemRequest request) => ToAction(await _items.SaveAsync(request, CurrentUserId));

    /// <summary>Needs the delete permission; refused while purchases, damages or stock refer to the item.</summary>
    [HttpPost]
    public async Task<IActionResult> Delete(DeleteByIdRequest request) =>
        ToDeleteAction(await _items.DeleteAsync(request.Id, CurrentUserId, CurrentUserIsSuperUser));
}

/// <summary>Back Office > Setup > Item Setup > Excel upload (legacy frmExcelDataUpload).</summary>
[Authorize(Policy = AppModules.BackOffice)]
[MenuPermission(BackOfficeMenus.ItemExcelUpload)]
public class ItemExcelUploadController : SetupControllerBase
{
    private const string XlsxType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const long RequestLimit = ItemExcelRules.MaxFileBytes + 64 * 1024;

    private readonly IItemExcelService _upload;

    public ItemExcelUploadController(IItemExcelService upload)
    {
        _upload = upload;
    }

    /// <summary>An empty workbook with the six sheets and their columns.</summary>
    [HttpGet]
    public IActionResult Template() => File(_upload.BuildTemplate(), XlsxType, "ItemSetupUpload.xlsx");

    /// <summary>Reads the workbook and checks every row of every sheet; nothing is saved.</summary>
    [HttpPost]
    [RequestSizeLimit(RequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = RequestLimit)]
    public async Task<IActionResult> Read(IFormFile? file)
    {
        var (stream, problem) = await OpenAsync(file);
        if (stream is null)
            return BadRequest(Result.Fail(problem!));
        await using (stream)
        {
            return ToAction(await _upload.ReadAsync(stream));
        }
    }

    /// <summary>Uploads one sheet of the workbook (sheet = Category, Kitchen, Options, Addons, Item or ItemsOptions).</summary>
    [HttpPost]
    [RequestSizeLimit(RequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = RequestLimit)]
    public async Task<IActionResult> Upload(IFormFile? file, [FromForm] string? sheet)
    {
        var (stream, problem) = await OpenAsync(file);
        if (stream is null)
            return BadRequest(Result.Fail(problem!));
        await using (stream)
        {
            return ToAction(await _upload.UploadAsync(stream, sheet, CurrentUserId));
        }
    }

    private static async Task<(MemoryStream? Stream, string? Problem)> OpenAsync(IFormFile? file)
    {
        if (file is null || file.Length == 0)
            return (null, "Choose the Excel file.");
        if (file.Length > ItemExcelRules.MaxFileBytes)
            return (null, "The file can be at most 5 MB.");
        var extension = Path.GetExtension(file.FileName);
        if (!string.Equals(extension, ".xlsx", StringComparison.OrdinalIgnoreCase))
            return (null, string.Equals(extension, ".xls", StringComparison.OrdinalIgnoreCase)
                ? "Old .xls files can't be read. Open the file in Excel, save it as an Excel Workbook (.xlsx) and choose it again."
                : "Invalid file format. Choose an Excel workbook (.xlsx).");

        var stream = new MemoryStream();
        await file.CopyToAsync(stream);
        stream.Position = 0;
        return (stream, null);
    }
}
