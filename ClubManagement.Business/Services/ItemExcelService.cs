using System.Globalization;
using ClosedXML.Excel;
using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;
using Microsoft.Data.SqlClient;

namespace ClubManagement.Business.Services;

/// <summary>
/// Item Setup > Excel upload: legacy frmExcelDataUpload. One workbook holds up to six sheets with legacy's sheet and
/// column names; each is uploaded on its own and only adds records. As legacy, a row whose id (or name) is already in
/// the database stops the upload, and all of a sheet's rows are saved or none.
/// Added on the web: the file is read and every row checked before anything is saved, with the reason shown per row;
/// rows are also checked against each other (a repeated id or name in the sheet), and numbers, Y/N flags, lengths and
/// references (kitchen, category, item, option) are checked so the database never refuses a row half-way.
/// Fixed on the web: legacy's Item check refused every item of a category that already had items
/// (its duplicate query matched Item_CategoryId), so items could only go into new categories.
/// </summary>
public class ItemExcelService : IItemExcelService
{
    private const int ProblemsShown = 10;

    private readonly IItemExcelRepository _repository;

    public ItemExcelService(IItemExcelRepository repository)
    {
        _repository = repository;
    }

    /// <summary>A workbook with the six sheets and their header rows (legacy had no format to download).</summary>
    public byte[] BuildTemplate()
    {
        using var workbook = new XLWorkbook();
        foreach (var definition in ItemExcelRules.Sheets)
        {
            var sheet = workbook.Worksheets.Add(definition.SheetName);
            for (var c = 0; c < definition.Columns.Length; c++)
            {
                sheet.Cell(1, c + 1).Value = definition.Columns[c];
                sheet.Column(c + 1).Style.NumberFormat.Format = "@";
                sheet.Column(c + 1).Width = Math.Max(14, definition.Columns[c].Length + 4);
            }
            sheet.Row(1).Style.Font.Bold = true;
            sheet.SheetView.FreezeRows(1);
        }

        // Prices are numbers, not text.
        foreach (var (sheetName, columns) in new[]
                 {
                     ("OptionList", new[] { 3, 4, 6 }), ("Addons", new[] { 3 }), ("Item", new[] { 4, 5 }), ("ItemsOptions", new[] { 4, 5 }),
                 })
        {
            foreach (var c in columns)
            {
                workbook.Worksheet(sheetName).Column(c).Style.NumberFormat.Format = "General";
            }
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    /// <summary>Reads every known sheet of the workbook and checks its rows; nothing is saved.</summary>
    public async Task<Result<ItemExcelReadResponse>> ReadAsync(Stream content)
    {
        var read = Open(content);
        if (read.Problem is not null)
            return Result<ItemExcelReadResponse>.Fail(read.Problem);
        if (read.Sheets.All(s => !s.Found))
            return Result<ItemExcelReadResponse>.Fail(
                "The file has none of the sheets this upload reads (" + string.Join(", ", ItemExcelRules.Sheets.Select(s => s.SheetName))
                + "). Download the format and fill it in.");

        var context = await _repository.GetContextAsync();
        var response = new ItemExcelReadResponse();
        foreach (var raw in read.Sheets)
        {
            response.Sheets.Add(Check(raw, context).Dto);
        }
        return Result<ItemExcelReadResponse>.Success(response);
    }

    /// <summary>legacy btn...Upload_Click: reads the sheet again, checks every row, then saves all rows or none.</summary>
    public async Task<Result<ItemExcelUploadResultDto>> UploadAsync(Stream content, string? sheetKey, string userId)
    {
        if (!Enum.TryParse<ItemExcelSheet>(sheetKey?.Trim(), true, out var sheet) || !Enum.IsDefined(sheet))
            return Result<ItemExcelUploadResultDto>.Fail("Choose which sheet to upload.");

        var definition = ItemExcelRules.Definition(sheet);
        var read = Open(content);
        if (read.Problem is not null)
            return Result<ItemExcelUploadResultDto>.Fail(read.Problem);

        var raw = read.Sheets.First(s => s.Definition.Sheet == sheet);
        if (!raw.Found)
            return Result<ItemExcelUploadResultDto>.Fail($"The file has no sheet named {definition.SheetName}.");

        var context = await _repository.GetContextAsync();
        var checkedSheet = Check(raw, context);
        if (checkedSheet.Dto.Problem.Length > 0)
            return Result<ItemExcelUploadResultDto>.Fail(checkedSheet.Dto.Problem);
        if (checkedSheet.Dto.Rows.Count == 0)
            return Result<ItemExcelUploadResultDto>.Fail($"No data for save: the {definition.SheetName} sheet has no rows under the header.");

        var problems = checkedSheet.Dto.Rows.Where(r => r.Problem.Length > 0).ToList();
        if (problems.Count > 0)
        {
            var lines = problems.Take(ProblemsShown).Select(r => $"Row {r.RowNumber}: {r.Problem}").ToList();
            if (problems.Count > ProblemsShown)
                lines.Add($"…and {problems.Count - ProblemsShown} more.");
            return Result<ItemExcelUploadResultDto>.Fail(
                $"Upload Fail: {Rows(problems.Count)} of the {definition.SheetName} sheet can't be uploaded, so nothing was saved.\n" + string.Join("\n", lines));
        }

        try
        {
            var user = userId;
            switch (sheet)
            {
                case ItemExcelSheet.Category:
                    await _repository.InsertCategoriesAsync(checkedSheet.Categories);
                    break;
                case ItemExcelSheet.Kitchen:
                    await _repository.InsertKitchensAsync(checkedSheet.Kitchens, SetupRules.FitUser(user, 30));     // Department.CreatedBy nvarchar(30)
                    break;
                case ItemExcelSheet.Options:
                    await _repository.InsertOptionsAsync(checkedSheet.Options, SetupRules.FitUser(user, 50));       // Options.UpdateBy nvarchar(50)
                    break;
                case ItemExcelSheet.Addons:
                    await _repository.InsertAddonsAsync(checkedSheet.Addons, SetupRules.FitUser(user, 350));        // AddonsSetup.UpdateBy nvarchar(350)
                    break;
                case ItemExcelSheet.Item:
                    await _repository.InsertItemsAsync(checkedSheet.Items, SetupRules.FitUser(user, 50));           // Items.CreatedBy nvarchar(50)
                    break;
                case ItemExcelSheet.ItemsOptions:
                    await _repository.InsertItemOptionsAsync(checkedSheet.ItemOptions, SetupRules.FitUser(user, 50)); // ItemsOptions.UpdateBy nvarchar(50)
                    break;
            }
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            return Result<ItemExcelUploadResultDto>.Fail(
                $"Upload Fail: some rows of the {definition.SheetName} sheet were added by someone else meanwhile, so nothing was saved. Choose the file again to see which.");
        }
        catch (SqlException ex) when (ex.Number is 547 or 8152 or 2628 or 8114 or 245)
        {
            return Result<ItemExcelUploadResultDto>.Fail(
                $"Upload Fail: the database refused a row of the {definition.SheetName} sheet, so nothing was saved. Choose the file again to check the rows.");
        }

        var count = checkedSheet.Dto.Rows.Count;
        return SetupRules.Saved(new ItemExcelUploadResultDto { Sheet = sheet.ToString(), RowsSaved = count },
            $"Successfully imported {Rows(count)} from the {definition.SheetName} sheet.");
    }

    // ---------- Reading the workbook ----------

    private sealed class RawSheet
    {
        public required ItemExcelSheetDefinition Definition { get; init; }
        public bool Found { get; set; }
        public string? Problem { get; set; }

        /// <summary>Sheet row number and the cells, in Definition.Columns order.</summary>
        public List<(int RowNumber, string[] Cells)> Rows { get; } = new();
    }

    private sealed record ReadResult(List<RawSheet> Sheets, string? Problem);

    private static ReadResult Open(Stream content)
    {
        var sheets = ItemExcelRules.Sheets.Select(d => new RawSheet { Definition = d }).ToList();
        try
        {
            using var workbook = new XLWorkbook(content);
            foreach (var raw in sheets)
            {
                var sheet = workbook.Worksheets.FirstOrDefault(w =>
                    string.Equals(w.Name.Trim(), raw.Definition.SheetName, StringComparison.OrdinalIgnoreCase));
                if (sheet is null)
                    continue;
                raw.Found = true;
                ReadSheet(sheet, raw);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return new ReadResult(sheets, "This file can't be read. Save it as an Excel workbook (.xlsx) and try again.");
        }
        return new ReadResult(sheets, null);
    }

    /// <summary>Legacy read columns by header name (HDR=Yes), so their order in the sheet does not matter.</summary>
    private static void ReadSheet(IXLWorksheet sheet, RawSheet raw)
    {
        var lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
        var headers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var c = 1; c <= lastColumn; c++)
        {
            var name = sheet.Cell(1, c).GetFormattedString().Trim();
            if (name.Length > 0)
                headers.TryAdd(name, c);
        }

        var missing = raw.Definition.Columns.Where(c => !headers.ContainsKey(c)).ToList();
        if (missing.Count > 0)
        {
            raw.Problem = $"The {raw.Definition.SheetName} sheet has no column {string.Join(", ", missing)} in its first row. "
                          + $"Its first row must hold {string.Join(", ", raw.Definition.Columns)}. Download the format and fill it in.";
            return;
        }

        var columns = raw.Definition.Columns.Select(c => headers[c]).ToArray();
        var last = sheet.LastRowUsed()?.RowNumber() ?? 1;
        for (var r = 2; r <= last; r++)
        {
            var cells = columns.Select(c => Text(sheet.Cell(r, c))).ToArray();
            if (cells.All(c => c.Length == 0))
                continue;
            raw.Rows.Add((r, cells));
            if (raw.Rows.Count > ItemExcelRules.MaxRows)
            {
                raw.Problem = $"The {raw.Definition.SheetName} sheet can hold at most {ItemExcelRules.MaxRows} rows.";
                raw.Rows.Clear();
                return;
            }
        }
    }

    private static string Text(IXLCell cell)
    {
        try
        {
            return cell.Value.Type switch
            {
                XLDataType.Number => cell.Value.GetNumber().ToString("0.############", CultureInfo.InvariantCulture),
                XLDataType.Text => cell.Value.GetText().Trim(),
                XLDataType.Blank => string.Empty,
                XLDataType.Boolean => cell.Value.GetBoolean() ? "Y" : "N",
                _ => cell.GetFormattedString().Trim(),
            };
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return cell.GetFormattedString().Trim();
        }
    }

    // ---------- Checking ----------

    private sealed class CheckedSheet
    {
        public ItemExcelSheetDto Dto { get; } = new();
        public List<ExcelCategoryLine> Categories { get; } = new();
        public List<ExcelKitchenLine> Kitchens { get; } = new();
        public List<ExcelOptionLine> Options { get; } = new();
        public List<ExcelAddonLine> Addons { get; } = new();
        public List<ExcelItemLine> Items { get; } = new();
        public List<ExcelItemOptionLine> ItemOptions { get; } = new();
    }

    private static CheckedSheet Check(RawSheet raw, ItemExcelContext context)
    {
        var result = new CheckedSheet();
        var dto = result.Dto;
        dto.Sheet = raw.Definition.Sheet.ToString();
        dto.SheetName = raw.Definition.SheetName;
        dto.Title = raw.Definition.Title;
        dto.Found = raw.Found;
        dto.Columns = raw.Definition.Columns.ToList();
        dto.Problem = raw.Problem ?? string.Empty;
        if (!raw.Found || dto.Problem.Length > 0)
            return result;

        // Ids and names seen in earlier rows of the sheet, to refuse repeats.
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // Items Options: the item and limits each group was first given, and the options already in it.
        var groups = new Dictionary<string, (string ItemId, int Min, int Max)>(StringComparer.OrdinalIgnoreCase);
        var kitchenIds = context.KitchenIds.Select(k => k.ToString(CultureInfo.InvariantCulture)).ToHashSet();
        var itemIds = context.ItemCategories.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var (rowNumber, cells) in raw.Rows)
        {
            var problems = new List<string>();
            switch (raw.Definition.Sheet)
            {
                case ItemExcelSheet.Category:
                {
                    var id = RequiredText(cells[0], "Category_Id", 10, problems);
                    var name = RequiredText(cells[1], "Category_Name", 50, problems);
                    Unique(id, "Category_Id", context.CategoryIds, seenIds, problems);
                    Unique(name, "Category_Name", context.CategoryNames, seenNames, problems);
                    if (problems.Count == 0)
                        result.Categories.Add(new ExcelCategoryLine(id!, name!));
                    break;
                }
                case ItemExcelSheet.Kitchen:
                {
                    var id = ReadInt(cells[0], "ID", 1, int.MaxValue, problems);
                    var name = RequiredText(cells[1], "KitchenName", 80, problems);
                    Unique(id?.ToString(CultureInfo.InvariantCulture), "ID", kitchenIds, seenIds, problems);
                    Unique(name, "KitchenName", context.KitchenNames, seenNames, problems);
                    if (problems.Count == 0)
                        result.Kitchens.Add(new ExcelKitchenLine(id!.Value, name!));
                    break;
                }
                case ItemExcelSheet.Options:
                {
                    var id = RequiredText(cells[0], "OptionsID", ItemsOptionsRules.OptionIdMax, problems);
                    var name = RequiredText(cells[1], "Options_Name", 250, problems);
                    var price = ReadAmount(cells[2], "Price", required: true, problems);
                    var hh = ReadAmount(cells[3], "HHPrice", required: false, problems);
                    var kitchen = KitchenRef(cells[4], "Kitchen_ID", context, problems);
                    var shot = ReadAmount(cells[5], "ShotValue", required: false, problems);
                    Unique(id, "OptionsID", context.OptionIds, seenIds, problems);
                    Unique(name, "Options_Name", context.OptionNames, seenNames, problems);
                    if (problems.Count == 0)
                        result.Options.Add(new ExcelOptionLine(id!, name!, price!.Value, hh ?? 0m, kitchen!.Value, shot ?? 0m));
                    break;
                }
                case ItemExcelSheet.Addons:
                {
                    var id = RequiredText(cells[0], "Addons_Id", 5, problems);
                    var name = RequiredText(cells[1], "Addons_Name", 350, problems);
                    var price = ReadAmount(cells[2], "Addons_Price", required: true, problems);
                    Unique(id, "Addons_Id", context.AddonIds, seenIds, problems);
                    Unique(name, "Addons_Name", context.AddonNames, seenNames, problems);
                    if (problems.Count == 0)
                        result.Addons.Add(new ExcelAddonLine(id!, name!, price!.Value));
                    break;
                }
                case ItemExcelSheet.Item:
                {
                    var itemId = RequiredText(cells[0], "Item_id", 9, problems);
                    if (itemId is not null && itemId.Any(ch => ch is < '0' or > '9'))
                    {
                        problems.Add("Item_id must be a whole number such as 669 (item ids are numbers).");
                        itemId = null;
                    }
                    var categoryId = RequiredText(cells[1], "Item_CategoryId", 10, problems);
                    if (categoryId is not null && !context.CategoryIds.Contains(categoryId))
                        problems.Add($"Category {categoryId} is not in the database (upload the Category sheet first).");
                    var name = RequiredText(cells[2], "Item_name", ItemRules.NameMax, problems);
                    if (name is not null && !ItemRules.FitsItemName(name))
                        problems.Add("Item_name can use English letters, numbers and common symbols only.");
                    var price = ReadAmount(cells[3], "Item_Price", required: true, problems);
                    var hh = ReadAmount(cells[4], "Item_HHPrice", required: false, problems);
                    var kitchen = KitchenRef(cells[5], "KitchenID", context, problems);
                    var hhApplicable = ReadFlag(cells[6], "HHAplicable", problems);
                    var optionsAvailable = ReadFlag(cells[7], "OptionsAplicable", problems);
                    var optionsPrice = ReadFlag(cells[8], "Option_Price_Applicable", problems);
                    Unique(itemId, "Item_id", itemIds, seenIds, problems);
                    Unique(name, "Item_name", context.ItemNames, seenNames, problems);
                    if (problems.Count == 0)
                        result.Items.Add(new ExcelItemLine(itemId!, categoryId!, name!, price!.Value, hh ?? 0m, kitchen!.Value,
                            hhApplicable!, optionsAvailable!, optionsPrice!));
                    break;
                }
                case ItemExcelSheet.ItemsOptions:
                {
                    var itemId = RequiredText(cells[0], "ItemID", ItemsOptionsRules.ItemIdMax, problems);
                    if (itemId is not null && !context.ItemCategories.ContainsKey(itemId))
                        problems.Add($"Item {itemId} is not in the database (upload the Item sheet first).");
                    var group = RequiredText(cells[1], "Item_Option_Group", ItemsOptionsRules.GroupNameMax, problems);
                    if (group is not null && context.OptionGroups.Contains(group))
                        problems.Add($"Option group {group} is already in the database.");
                    var optionId = RequiredText(cells[2], "OptionsID", ItemsOptionsRules.OptionIdMax, problems);
                    if (optionId is not null && !context.OptionIds.Contains(optionId))
                        problems.Add($"Option {optionId} is not in the database (upload the OptionList sheet first).");
                    var min = ReadInt(cells[3], "Min_Option", 0, ItemExcelRules.MinOptionMax, problems);
                    var max = ReadInt(cells[4], "Max_Option", 0, ItemExcelRules.MaxOptionMax, problems);
                    if (min is { } mn && max is { } mx && mx < mn)
                        problems.Add("Max_Option can't be less than Min_Option.");

                    if (group is not null && itemId is not null && min is not null && max is not null)
                    {
                        if (groups.TryGetValue(group, out var first))
                        {
                            if (!string.Equals(first.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                                problems.Add($"Option group {group} is given to item {first.ItemId} in an earlier row; a group belongs to one item.");
                            else if (first.Min != min || first.Max != max)
                                problems.Add($"Option group {group} has Min_Option {first.Min} and Max_Option {first.Max} in an earlier row; use the same in every row of a group.");
                        }
                        else
                        {
                            groups[group] = (itemId, min.Value, max.Value);
                        }
                    }
                    if (group is not null && optionId is not null && !seenIds.Add(group + "\u0001" + optionId))
                        problems.Add($"Option {optionId} is repeated in group {group}.");

                    if (problems.Count == 0)
                        result.ItemOptions.Add(new ExcelItemOptionLine(itemId!, group!, optionId!, min!.Value, max!.Value));
                    break;
                }
            }

            dto.Rows.Add(new ItemExcelRowDto { RowNumber = rowNumber, Values = cells.ToList(), Problem = string.Join(" ", problems) });
        }
        return result;
    }

    private static string? RequiredText(string value, string column, int max, List<string> problems)
    {
        var text = value.Trim();
        if (text.Length == 0)
        {
            problems.Add($"{column} is empty.");
            return null;
        }
        if (text.Length > max)
        {
            problems.Add($"{column} can be at most {max} characters.");
            return null;
        }
        return text;
    }

    /// <summary>Refuses a value already in the database (legacy's check) or in an earlier row of the sheet.</summary>
    private static void Unique(string? value, string column, ISet<string> inDatabase, HashSet<string> seen, List<string> problems)
    {
        if (value is null)
            return;
        if (inDatabase.Contains(value))
            problems.Add($"{column} \"{value}\" is already in the database.");
        else if (!seen.Add(column + "\u0001" + value))
            problems.Add($"{column} \"{value}\" is repeated in the sheet.");
    }

    private static int? ReadInt(string value, string column, int min, int max, List<string> problems)
    {
        var text = value.Trim();
        if (text.Length == 0)
        {
            problems.Add($"{column} is empty.");
            return null;
        }
        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
        {
            problems.Add($"{column} must be a whole number (\"{Short(text)}\").");
            return null;
        }
        if (number < min || number > max)
        {
            problems.Add(max == int.MaxValue ? $"{column} must be {min} or more." : $"{column} must be from {min} to {max}.");
            return null;
        }
        return number;
    }

    /// <summary>A price: 0 to 10,000,000 with at most 2 decimals. An optional one that is empty is 0.</summary>
    private static decimal? ReadAmount(string value, string column, bool required, List<string> problems)
    {
        var text = value.Trim();
        if (text.Length == 0)
        {
            if (required)
                problems.Add($"{column} is empty.");
            return null;
        }
        if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount))
        {
            problems.Add($"{column} must be a number (\"{Short(text)}\").");
            return null;
        }
        if (amount < 0 || amount > ItemExcelRules.AmountMax)
        {
            problems.Add($"{column} must be from 0 to {ItemExcelRules.AmountMax:#,0}.");
            return null;
        }
        if (decimal.Round(amount, 2) != amount)
        {
            problems.Add($"{column} can have at most 2 decimal places.");
            return null;
        }
        return amount;
    }

    private static int? KitchenRef(string value, string column, ItemExcelContext context, List<string> problems)
    {
        var id = ReadInt(value, column, 1, int.MaxValue, problems);
        if (id is { } kitchenId && !context.KitchenIds.Contains(kitchenId))
        {
            problems.Add($"Kitchen {kitchenId} is not in the database (upload the Kitchen sheet first).");
            return null;
        }
        return id;
    }

    /// <summary>Y or N (Yes / No / 1 / 0 / True / False are taken too); empty is N.</summary>
    private static string? ReadFlag(string value, string column, List<string> problems)
    {
        switch (value.Trim().ToUpperInvariant())
        {
            case "":
            case "N":
            case "NO":
            case "0":
            case "FALSE":
                return "N";
            case "Y":
            case "YES":
            case "1":
            case "TRUE":
                return "Y";
            default:
                problems.Add($"{column} must be Y or N (\"{Short(value.Trim())}\").");
                return null;
        }
    }

    private static string Short(string text) => text.Length <= 30 ? text : text[..30] + "…";

    private static string Rows(int n) => n == 1 ? "1 row" : $"{n} rows";
}
