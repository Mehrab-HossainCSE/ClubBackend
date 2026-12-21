using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Printer Setup: legacy PrinterManagement (same messages). Legacy's fixed form reached only the first three
/// areas; the web lists every area. Each area needs a printer, as legacy.
/// </summary>
public class PrinterSetupService : IPrinterSetupService
{
    private const int PrinterMax = 500;   // Area.PrinterName

    private readonly IPrinterSetupRepository _repository;

    public PrinterSetupService(IPrinterSetupRepository repository)
    {
        _repository = repository;
    }

    public async Task<PrinterSetupResponse> GetAsync() => new()
    {
        Areas = await _repository.GetAreasAsync(),
        PrinterNames = await _repository.GetPrinterNamesAsync()
    };

    public async Task<Result> SaveAsync(SavePrinterSetupRequest request)
    {
        var areas = (request.Areas ?? new List<AreaPrinterRequest>())
            .Select(a => new AreaPrinterRequest { AreaId = a.AreaId, PrinterName = a.PrinterName?.Trim() ?? string.Empty })
            .ToList();

        if (areas.Count == 0)
            return Result.Fail("Nothing to save.");
        if (areas.Select(a => a.AreaId).Distinct().Count() != areas.Count)
            return Result.Fail("An area is listed more than once. Reload the page and try again.");
        if (areas.Any(a => a.PrinterName.Length == 0))
            return Result.Fail("Please Select Printer Name");
        if (areas.Any(a => a.PrinterName.Length > PrinterMax))
            return Result.Fail($"Printer name can be at most {PrinterMax} characters.");

        return await _repository.SaveAsync(areas)
            ? Result.Success("Saved Successfully...")
            : Result.Fail("An area was not found. Reload the page and try again.");
    }
}
