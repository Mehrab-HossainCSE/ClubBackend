using System.Globalization;
using ClosedXML.Excel;
using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Raw Material Setup > Excel Upload: legacy frmRawMaterialExcelDataUpload. The sheet has legacy's columns, so a sheet
/// made for the old program still uploads. Added on the web: every row is checked against the database before
/// anything is posted (legacy posted whatever the grid held), rows with quantity 0 are left out (legacy wrote empty
/// receiving lines and stock rows for them), the raw material's name, unit and conversion rate come from the database
/// (not the sheet), the supplier is chosen on the page, and the kitchen upload stops when the store is short.
/// </summary>
public class RawMaterialExcelService : IRawMaterialExcelService
{
    private const int UserMax = 30;
    private const int ProblemsShown = 10;

    private static readonly string[] DateFormats =
    {
        "yyyy-MM-dd", "yyyy/MM/dd", "yyyy-MM-dd HH:mm:ss", "M/d/yyyy", "M/d/yyyy h:mm:ss tt", "M/d/yyyy H:mm:ss",
        "d-MMM-yyyy", "dd-MMM-yyyy", "d MMM yyyy",
    };

    private readonly IRawMaterialExcelRepository _repository;

    public RawMaterialExcelService(IRawMaterialExcelRepository repository)
    {
        _repository = repository;
    }

    public async Task<RawMaterialExcelInfoDto> GetInfoAsync()
    {
        var (warehouse, kitchen) = await _repository.GetLastUploadsAsync();
        return new RawMaterialExcelInfoDto
        {
            TracksExpiry = await _repository.TracksExpiryAsync(),
            Suppliers = await _repository.GetSuppliersAsync(),
            LastWarehouseUpload = warehouse?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            LastKitchenUpload = kitchen?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
        };
    }

    /// <summary>
    /// btnDownloadWarehouse_Click: every raw material with BAL_QTY 0, the store's shop id (9999) and its CPU. Legacy saved
    /// an Open XML workbook under an .xls name; this is an .xlsx with the same columns. The expire date is today + 10
    /// days, as legacy, while expiry is tracked, and 3000-01-01 (the date every lot gets) while it is not.
    /// </summary>
    public async Task<(byte[] Content, string FileName)> BuildTemplateAsync(string userId)
    {
        var rawMaterials = await _repository.GetRawMaterialsAsync();
        var tracksExpiry = await _repository.TracksExpiryAsync();
        var today = DateTime.Today;
        var expire = tracksExpiry ? today.AddDays(10) : RawMaterialExcelRules.NoExpiryDate;

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(RawMaterialExcelRules.SheetName);
        for (var c = 0; c < RawMaterialExcelRules.Columns.Length; c++)
        {
            sheet.Cell(1, c + 1).Value = RawMaterialExcelRules.Columns[c];
        }
        sheet.Row(1).Style.Font.Bold = true;

        var row = 2;
        foreach (var r in rawMaterials)
        {
            sheet.Cell(row, 1).Value = expire;
            sheet.Cell(row, 2).Value = RawMaterialExcelRules.StoreShopId;
            sheet.Cell(row, 3).Value = r.Id;
            sheet.Cell(row, 4).Value = r.Name;
            sheet.Cell(row, 5).Value = r.Cpu;
            sheet.Cell(row, 6).Value = 0;
            sheet.Cell(row, 7).Value = r.UnitTypeId;
            sheet.Cell(row, 8).Value = userId;
            sheet.Cell(row, 9).Value = today;
            sheet.Cell(row, 10).Value = 0;
            sheet.Cell(row, 11).Value = r.ConversionRate;
            row++;
        }

        sheet.Column(1).Style.DateFormat.Format = "yyyy-mm-dd";
        sheet.Column(9).Style.DateFormat.Format = "yyyy-mm-dd";
        sheet.Column(2).Style.NumberFormat.Format = "@";
        var widths = new[] { 12, 8, 14, 40, 12, 10, 8, 12, 12, 8, 15 };
        for (var c = 0; c < widths.Length; c++)
        {
            sheet.Column(c + 1).Width = widths[c];
        }
        sheet.SheetView.FreezeRows(1);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return (stream.ToArray(), $"RawMaterialStockList{today:yyyyMMdd}.xlsx");
    }

    /// <summary>btnChooseExcel_Click: the first sheet, from row 2, checked row by row.</summary>
    public async Task<Result<ExcelReadResponse>> ReadAsync(Stream content)
    {
        List<RowInput> inputs;
        try
        {
            using var workbook = new XLWorkbook(content);
            var sheet = workbook.Worksheets.FirstOrDefault();
            if (sheet is null)
                return Result<ExcelReadResponse>.Fail("The file has no sheet.");

            var headerProblem = CheckHeader(sheet);
            if (headerProblem is not null)
                return Result<ExcelReadResponse>.Fail(headerProblem);

            inputs = ReadRows(sheet);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return Result<ExcelReadResponse>.Fail("This file can't be read. Save it as an Excel workbook (.xlsx) and try again.");
        }

        if (inputs.Count == 0)
            return Result<ExcelReadResponse>.Fail("The sheet has no rows under the header.");
        if (inputs.Count > RawMaterialExcelRules.MaxRows)
            return Result<ExcelReadResponse>.Fail($"A sheet can hold at most {RawMaterialExcelRules.MaxRows} rows.");

        var context = await LoadContextAsync();
        var response = new ExcelReadResponse { Rows = inputs.Select(i => Check(i, context).Row).ToList() };
        return Result<ExcelReadResponse>.Success(response);
    }

    /// <summary>btnSave_Click ("Warehouse Upload"): every row with a quantity, whichever shop, into the store.</summary>
    public async Task<Result<ExcelUploadResultDto>> PostWarehouseAsync(PostWarehouseUploadRequest request, string userId)
    {
        if (request.SupplierId is not > 0)
            return Result<ExcelUploadResultDto>.Fail("Choose the supplier.");

        var context = await LoadContextAsync();
        var checkedRows = request.Rows.Select(r => Check(FromRequest(r), context)).ToList();
        var toPost = checkedRows.Where(c => c.Row.Qty != 0).ToList();
        if (toPost.Count == 0)
            return Result<ExcelUploadResultDto>.Fail("No row has a BAL_QTY above 0, so there is nothing to upload.");

        var problem = ProblemText(toPost);
        if (problem is not null)
            return Result<ExcelUploadResultDto>.Fail(problem);

        var (supplierFound, challanNo) = await _repository.PostWarehouseAsync(
            request.SupplierId.Value, toPost.Select(c => c.Line!).ToList(), SetupRules.FitUser(userId, UserMax));
        if (!supplierFound)
            return Result<ExcelUploadResultDto>.Fail("The selected supplier no longer exists. Reload the page and choose another.");

        var result = new ExcelUploadResultDto { ChallanNo = challanNo, RowsPosted = toPost.Count, RowsSkipped = checkedRows.Count - toPost.Count };
        return SetupRules.Saved(result, $"Data Saved Successfully. Receiving challan {challanNo}: {Rows(result.RowsPosted)} received into the store"
                                        + (result.RowsSkipped > 0 ? $", {Rows(result.RowsSkipped)} with BAL_QTY 0 left out." : "."));
    }

    /// <summary>btnKitchenUpload_Click: the kitchen rows (shop id other than 9999) issued from the store to their kitchens.</summary>
    public async Task<Result<ExcelUploadResultDto>> PostKitchenAsync(PostKitchenUploadRequest request, string userId)
    {
        var context = await LoadContextAsync();
        var checkedRows = request.Rows.Select(r => Check(FromRequest(r), context)).ToList();
        var toPost = checkedRows
            .Where(c => c.Row.Qty != 0 && (c.Row.ShopId ?? string.Empty).Trim() != RawMaterialExcelRules.StoreShopId)
            .ToList();
        if (toPost.Count == 0)
            return Result<ExcelUploadResultDto>.Fail("No kitchen row (shop id other than 9999) has a BAL_QTY above 0, so there is nothing to issue.");

        var problem = ProblemText(toPost);
        if (problem is not null)
            return Result<ExcelUploadResultDto>.Fail(problem);

        var (challanNo, shortages) = await _repository.PostKitchenAsync(toPost.Select(c => c.Line!).ToList(), SetupRules.FitUser(userId, UserMax));
        if (shortages.Count > 0)
        {
            var lines = shortages.Take(ProblemsShown)
                .Select(s => $"{s.RawMaterialName}: needs {s.Needed:#,0.####}, the store has {s.Available:#,0.####}").ToList();
            if (shortages.Count > ProblemsShown)
                lines.Add($"…and {shortages.Count - ProblemsShown} more.");
            return Result<ExcelUploadResultDto>.Fail(
                "The store doesn't hold enough to issue these (run the warehouse upload first, or lower the kitchen quantities):\n"
                + string.Join("\n", lines));
        }

        var result = new ExcelUploadResultDto { ChallanNo = challanNo, RowsPosted = toPost.Count, RowsSkipped = checkedRows.Count - toPost.Count };
        return SetupRules.Saved(result, $"Data Saved Successfully. Kitchen issue challan {challanNo}: {Rows(result.RowsPosted)} issued to the kitchens"
                                        + (result.RowsSkipped > 0 ? $", {Rows(result.RowsSkipped)} (store rows or BAL_QTY 0) left out." : "."));
    }

    // ---------- Reading the sheet ----------

    /// <summary>The columns read must carry legacy's names, so a sheet of another kind is not taken for this one.</summary>
    private static string? CheckHeader(IXLWorksheet sheet)
    {
        for (var c = 1; c <= 6; c++)
        {
            var name = sheet.Cell(1, c).GetFormattedString().Trim();
            if (!string.Equals(name, RawMaterialExcelRules.Columns[c - 1], StringComparison.OrdinalIgnoreCase))
                return "This isn't the Excel Upload sheet: its first row must be " + string.Join(", ", RawMaterialExcelRules.Columns.Take(6))
                       + "… Download the format and fill it in.";
        }
        return null;
    }

    private static List<RowInput> ReadRows(IXLWorksheet sheet)
    {
        var inputs = new List<RowInput>();
        var last = sheet.LastRowUsed()?.RowNumber() ?? 1;
        for (var r = 2; r <= last; r++)
        {
            var cells = Enumerable.Range(1, 6).Select(c => sheet.Cell(r, c)).ToArray();
            if (cells.All(c => c.Value.IsBlank || c.GetFormattedString().Trim() == string.Empty))
                continue;

            var input = new RowInput { RowNumber = r, ShopId = Text(cells[1]) };
            input.Expire = ReadDate(cells[0], out var dateProblem);
            input.ExpireProblem = dateProblem;
            input.RawMaterialId = ReadId(cells[2], input.Problems);
            input.Cpu = ReadNumber(cells[4], "CPU", input.Problems);
            input.Qty = ReadNumber(cells[5], "BAL_QTY", input.Problems);
            inputs.Add(input);
            if (inputs.Count > RawMaterialExcelRules.MaxRows)
                break;
        }
        return inputs;
    }

    private static string Text(IXLCell cell) => cell.Value.Type switch
    {
        XLDataType.Number => cell.Value.GetNumber().ToString(CultureInfo.InvariantCulture),
        XLDataType.Text => cell.Value.GetText().Trim(),
        XLDataType.Blank => string.Empty,
        _ => cell.GetFormattedString().Trim(),
    };

    private static decimal? ReadNumber(IXLCell cell, string label, List<string> problems)
    {
        switch (cell.Value.Type)
        {
            case XLDataType.Blank:
                return null;
            case XLDataType.Number:
                var d = cell.Value.GetNumber();
                if (Math.Abs(d) < 7.9e27)
                    return decimal.Round((decimal)d, 6);
                break;
            case XLDataType.Text:
                var text = cell.Value.GetText().Trim();
                if (text == string.Empty)
                    return null;
                if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
                    return value;
                break;
        }
        problems.Add($"{label} \"{cell.GetFormattedString().Trim()}\" is not a number.");
        return null;
    }

    private static int? ReadId(IXLCell cell, List<string> problems)
    {
        var inner = new List<string>();
        var value = ReadNumber(cell, "RawMeterialId", inner);
        if (inner.Count > 0 || (value is { } v && (v != decimal.Truncate(v) || v < 1 || v > int.MaxValue)))
        {
            problems.Add($"RawMeterialId \"{cell.GetFormattedString().Trim()}\" is not a raw material id.");
            return null;
        }
        return value is null ? null : (int)value.Value;
    }

    private static DateTime? ReadDate(IXLCell cell, out string? problem)
    {
        problem = null;
        switch (cell.Value.Type)
        {
            case XLDataType.Blank:
                return null;
            case XLDataType.DateTime:
                return cell.Value.GetDateTime().Date;
            case XLDataType.Number:
                var n = cell.Value.GetNumber();
                if (n is > 0 and < 2958466)
                    return DateTime.FromOADate(n).Date;
                break;
            case XLDataType.Text:
                var text = cell.Value.GetText().Trim();
                if (text == string.Empty)
                    return null;
                if (DateTime.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var date))
                    return date.Date;
                break;
        }
        problem = $"ExpireDate \"{cell.GetFormattedString().Trim()}\" is not a date (use a date such as 2027-01-31).";
        return null;
    }

    private static RowInput FromRequest(ExcelStockRowRequest r)
    {
        var input = new RowInput
        {
            RowNumber = r.RowNumber,
            ShopId = r.ShopId?.Trim() ?? string.Empty,
            RawMaterialId = r.RawMaterialId > 0 ? r.RawMaterialId : null,
            Cpu = r.Cpu,
            Qty = r.Qty,
        };
        var text = r.ExpireDate?.Trim() ?? string.Empty;
        if (text != string.Empty)
        {
            if (DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                input.Expire = date;
            else
                input.ExpireProblem = $"ExpireDate \"{text}\" is not a date (use a date such as 2027-01-31).";
        }
        return input;
    }

    // ---------- Checking a row ----------

    private async Task<CheckContext> LoadContextAsync() => new(
        await _repository.TracksExpiryAsync(),
        (await _repository.GetRawMaterialsAsync()).ToDictionary(r => r.Id),
        (await _repository.GetKitchensAsync()).ToDictionary(k => k.Id, k => k.Name));

    private static (ExcelStockRowDto Row, ExcelStockLine? Line) Check(RowInput input, CheckContext context)
    {
        var problems = new List<string>(input.Problems);
        var row = new ExcelStockRowDto
        {
            RowNumber = input.RowNumber,
            ShopId = input.ShopId,
            RawMaterialId = input.RawMaterialId ?? 0,
            Cpu = input.Cpu,
            Qty = input.Qty,
        };

        // Expire date: only read while expiry is tracked; otherwise every lot gets 3000-01-01, as the receiving screen does.
        DateTime expire = RawMaterialExcelRules.NoExpiryDate;
        if (context.TracksExpiry)
        {
            if (input.ExpireProblem is not null)
                problems.Add(input.ExpireProblem);
            else if (input.Expire is null)
                problems.Add("Enter the ExpireDate.");
            else if (input.Expire.Value <= DateTime.Today)
                problems.Add("The ExpireDate must be after today.");
            expire = input.Expire ?? expire;
        }
        row.ExpireDate = (context.TracksExpiry ? input.Expire : expire)?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;

        // Shop: the store or a kitchen.
        int? kitchenId = null;
        if (input.ShopId == string.Empty)
            problems.Add("Enter the ShopId (9999 for the store, or a kitchen's id).");
        else if (input.ShopId == RawMaterialExcelRules.StoreShopId)
            row.ShopName = "Store";
        else if (int.TryParse(input.ShopId, NumberStyles.None, CultureInfo.InvariantCulture, out var k) && context.Kitchens.TryGetValue(k, out var kitchen))
        {
            kitchenId = k;
            row.ShopName = kitchen;
            row.IsKitchen = true;
        }
        else
            problems.Add($"ShopId {input.ShopId} is neither the store (9999) nor a kitchen.");

        // Raw material.
        ExcelRawMaterialDto? rawMaterial = null;
        if (input.RawMaterialId is { } id)
        {
            if (context.RawMaterials.TryGetValue(id, out rawMaterial))
            {
                row.RawMaterialName = rawMaterial.Name;
                row.UnitName = rawMaterial.UnitName;
                row.RecipeUnitName = rawMaterial.RecipeUnitName;
                row.ConversionRate = rawMaterial.ConversionRate;
                if (rawMaterial.ConversionRate <= 0)
                    problems.Add($"{rawMaterial.Name} has no conversion rate. Set it in Raw Material first.");
            }
            else
                problems.Add($"Raw material {id} was not found.");
        }
        else if (!input.Problems.Any(p => p.StartsWith("RawMeterialId", StringComparison.Ordinal)))
            problems.Add("Enter the RawMeterialId.");

        CheckAmount(input.Qty, "BAL_QTY", problems, input.Problems);
        CheckAmount(input.Cpu, "CPU", problems, input.Problems);

        if (rawMaterial is not null && input.Qty is { } qty)
            row.StockQty = decimal.Round(qty * rawMaterial.ConversionRate, 4);

        row.Problem = string.Join(" ", problems);
        if (problems.Count > 0 || rawMaterial is null)
            return (row, null);

        return (row, new ExcelStockLine
        {
            RowNumber = input.RowNumber,
            ExpireDate = expire,
            KitchenId = kitchenId,
            RawMaterialId = rawMaterial.Id,
            RawMaterialName = rawMaterial.Name,
            UnitId = rawMaterial.UnitTypeId,
            UnitName = rawMaterial.UnitName,
            Cpu = input.Cpu!.Value,
            Qty = input.Qty!.Value,
            StockQty = row.StockQty,
        });
    }

    private static void CheckAmount(decimal? value, string label, List<string> problems, List<string> readProblems)
    {
        if (value is null)
        {
            if (!readProblems.Any(p => p.StartsWith(label + " ", StringComparison.Ordinal)))
                problems.Add($"Enter the {label}.");
            return;
        }
        if (value < 0 || value > RawMaterialExcelRules.AmountMax)
            problems.Add($"{label} must be from 0 to {RawMaterialExcelRules.AmountMax:#,0}.");
        else if (decimal.Round(value.Value, 4) != value.Value)
            problems.Add($"{label} can have at most 4 decimal places.");
    }

    private static string? ProblemText(IReadOnlyList<(ExcelStockRowDto Row, ExcelStockLine? Line)> rows)
    {
        var bad = rows.Where(r => r.Line is null).ToList();
        if (bad.Count == 0)
            return null;
        var lines = bad.Take(ProblemsShown).Select(r => $"Row {r.Row.RowNumber}: {r.Row.Problem}").ToList();
        if (bad.Count > ProblemsShown)
            lines.Add($"…and {bad.Count - ProblemsShown} more.");
        return $"Nothing was uploaded. Fix {Rows(bad.Count)} in the sheet and choose it again:\n" + string.Join("\n", lines);
    }

    private static string Rows(int count) => count == 1 ? "1 row" : $"{count} rows";

    private sealed class RowInput
    {
        public int RowNumber { get; init; }
        public string ShopId { get; init; } = string.Empty;
        public DateTime? Expire { get; set; }
        public string? ExpireProblem { get; set; }
        public int? RawMaterialId { get; set; }
        public decimal? Cpu { get; set; }
        public decimal? Qty { get; set; }
        public List<string> Problems { get; } = new();
    }

    private sealed record CheckContext(bool TracksExpiry, Dictionary<int, ExcelRawMaterialDto> RawMaterials, Dictionary<int, string> Kitchens);
}
