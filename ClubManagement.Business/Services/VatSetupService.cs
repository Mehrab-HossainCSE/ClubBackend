using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// VAT Setup: legacy FrmVATSetup (same message on save). Legacy only filtered keys (digits and one '.');
/// the web also requires a value (an empty one failed in SQL), keeps it from 0 to 100 and to the column's 4 decimals.
/// </summary>
public class VatSetupService : IVatSetupService
{
    private const decimal Max = 100m;
    private const int Decimals = 4;   // money

    private readonly IVatSetupRepository _repository;

    public VatSetupService(IVatSetupRepository repository)
    {
        _repository = repository;
    }

    public async Task<VatSetupDto> GetAsync() => new() { VatPercent = await _repository.GetAsync() ?? 0m };

    public async Task<Result> SaveAsync(VatSetupDto request)
    {
        if (request.VatPercent is not { } vat)
            return Result.Fail("Enter the VAT percent.");
        if (vat < 0 || vat > Max)
            return Result.Fail("VAT percent must be from 0 to 100.");
        if (decimal.Round(vat, Decimals) != vat)
            return Result.Fail("VAT percent can have at most 4 decimal places.");

        await _repository.SaveAsync(vat);
        return Result.Success("VAT Percent Set");
    }
}
