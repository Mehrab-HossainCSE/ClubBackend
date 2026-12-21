using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Credit Card Management: legacy CreditCardManagement (same messages; no delete). Agreed changes on the web:
/// adding a card works (legacy's insert had a syntax error), card names are unique, and the commission
/// must be a percentage.
/// </summary>
public class CreditCardService : ICreditCardService
{
    private readonly ICreditCardRepository _cards;

    public CreditCardService(ICreditCardRepository cards)
    {
        _cards = cards;
    }

    public Task<List<CreditCardDto>> GetAsync() => _cards.GetAllAsync();

    public async Task<Result<CreditCardDto>> SaveAsync(SaveCreditCardRequest request)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
            return Result<CreditCardDto>.Fail("Please, Input a card name.");

        var problems = new[]
        {
            SetupRules.CheckLength(name, 150, "Card name", out name),
            SetupRules.CheckPercent(request.BankCommission, "Bank commission", out var commission),
            SetupRules.CheckLength(request.AccBankCode, 10, "Bank code", out var bankCode),
            SetupRules.CheckLength(request.CommissionCode, 10, "Commission code", out var commissionCode)
        };
        var problem = problems.FirstOrDefault(p => p is not null);
        if (problem is not null)
            return Result<CreditCardDto>.Fail(problem);

        var card = new CreditCardDto
        {
            Id = request.Id ?? 0,
            Name = name,
            BankCommission = commission,
            AccBankCode = bankCode,
            CommissionCode = commissionCode
        };

        SetupSaveStatus status;
        if (card.Id > 0)
        {
            status = await _cards.UpdateAsync(card);
        }
        else
        {
            (status, var id) = await _cards.InsertAsync(card);
            card.Id = id;
        }

        if (status == SetupSaveStatus.Saved)
        {
            var result = Result<CreditCardDto>.Success(card);
            result.Messages.Add("Inserted Successfully...");
            return result;
        }
        return status == SetupSaveStatus.NameExists
            ? Result<CreditCardDto>.Fail($"A card named \"{name}\" already exists.")
            : Result<CreditCardDto>.Fail("This card was not found. Reload the page and try again.");
    }
}
