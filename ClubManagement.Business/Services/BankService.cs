using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Bank Management: legacy BankManagement (same success message; no delete). On the web a new bank keeps
/// its commission code and rate (legacy saved the name only), names are unique, and the rate must be a percentage.
/// </summary>
public class BankService : IBankService
{
    private readonly IBankRepository _banks;

    public BankService(IBankRepository banks)
    {
        _banks = banks;
    }

    public Task<List<BankDto>> GetAsync() => _banks.GetAllAsync();

    public async Task<Result<BankDto>> SaveAsync(SaveBankRequest request)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
            return Result<BankDto>.Fail("Please, Input a bank name.");

        var problems = new[]
        {
            SetupRules.CheckLength(name, 50, "Bank name", out name),
            SetupRules.CheckLength(request.CommissionCode, 50, "Commission code", out var commissionCode),
            SetupRules.CheckPercent(request.BankCommission, "Commission rate", out var commission)
        };
        var problem = problems.FirstOrDefault(p => p is not null);
        if (problem is not null)
            return Result<BankDto>.Fail(problem);

        var bank = new BankDto { Id = request.Id ?? 0, Name = name, CommissionCode = commissionCode, BankCommission = commission };

        SetupSaveStatus status;
        if (bank.Id > 0)
        {
            status = await _banks.UpdateAsync(bank);
        }
        else
        {
            (status, var id) = await _banks.InsertAsync(bank);
            bank.Id = id;
        }

        if (status == SetupSaveStatus.Saved)
        {
            var result = Result<BankDto>.Success(bank);
            result.Messages.Add("Inserted Successfully...");
            return result;
        }
        return status == SetupSaveStatus.NameExists
            ? Result<BankDto>.Fail($"A bank named \"{name}\" already exists.")
            : Result<BankDto>.Fail("This bank was not found. Reload the page and try again.");
    }
}
