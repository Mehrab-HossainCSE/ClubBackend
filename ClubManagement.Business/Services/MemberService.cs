using ClubManagement.Business.Helpers;
using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

public class MemberService : IMemberService
{
    private readonly IMemberRepository _members;

    public MemberService(IMemberRepository members)
    {
        _members = members;
    }

    public Task<MembersResponse> GetMembersAsync() => _members.GetMembersAsync();

    public async Task<Result<MemberDto>> SaveMemberAsync(SaveMemberRequest request, string userId)
    {
        var name = request.CusName?.Trim() ?? string.Empty;
        var category = request.CusCategory?.Trim() ?? string.Empty;
        if (name.Length == 0)
            return Result<MemberDto>.Fail("Customer name is required.");
        if (category.Length == 0)
            return Result<MemberDto>.Fail("Select a member category.");

        request.CusName = name;
        request.CusCategory = category;
        request.Phone = request.Phone?.Trim() ?? string.Empty;
        request.Email = request.Email?.Trim() ?? string.Empty;
        request.ClubName = request.ClubName?.Trim() ?? string.Empty;
        request.CardNo = request.CardNo?.Trim() ?? string.Empty;
        request.MembershipNo = request.MembershipNo?.Trim() ?? string.Empty;
        request.Active = request.Active?.Trim().ToUpperInvariant() == "NO" ? "NO" : "YES";
        if (!string.IsNullOrEmpty(request.Pin))
            request.Pin = LegacyPasswordHasher.Hash(request.Pin);

        var saved = await _members.SaveMemberAsync(request, userId);
        if (!saved.Saved)
            return Result<MemberDto>.Fail(saved.Message);

        return Result<MemberDto>.Success(new MemberDto
        {
            PrvCusId = saved.Id,
            CusName = request.CusName,
            CusCategory = request.CusCategory,
            Phone = request.Phone,
            Email = request.Email,
            ClubName = request.ClubName,
            CardNo = request.CardNo,
            MembershipNo = request.MembershipNo,
            Active = request.Active,
            IsMasterMember = request.IsMasterMember,
            CreditLimit = request.CreditLimit
        });
    }

    public Task<MemberLookupDto?> LookupMemberAsync(string cardOrMembershipNo) =>
        _members.LookupMemberAsync(cardOrMembershipNo);

    public Task<List<SetupOptionDto>> GetPaymentTypesAsync() => _members.GetPaymentTypesAsync();

    public async Task<Result> TopupAsync(MemberTopupRequest request, string userId)
    {
        if (request.Amount <= 0)
            return Result.Fail("Enter an amount.");
        if (string.IsNullOrWhiteSpace(request.CardOrMembershipNo))
            return Result.Fail("Enter member card or membership number.");
        if (string.IsNullOrWhiteSpace(request.PayType))
            return Result.Fail("Select a payment type.");

        var result = await _members.TopupAsync(request, userId);
        return result.Saved ? Result.Success(result.Message) : Result.Fail(result.Message);
    }

    public Task<List<MemberTopupDto>> GetTopupsAsync(string? memberId, string? cardOrMembershipNo, DateTime from, DateTime to) =>
        _members.GetTopupsAsync(memberId, cardOrMembershipNo, from, to);

    public async Task<Result> UpdateTopupPayTypeAsync(MemberTopupPayTypeRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.TopupId))
            return Result.Fail("Select a topup.");
        if (string.IsNullOrWhiteSpace(request.PayType))
            return Result.Fail("Select a payment type.");
        var result = await _members.UpdateTopupPayTypeAsync(request);
        return result.Saved ? Result.Success(result.Message) : Result.Fail(result.Message);
    }

    public async Task<Result> ChangePinAsync(ChangeMemberPinRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CardNo))
            return Result.Fail("Enter member card number.");
        if (string.IsNullOrEmpty(request.CurrentPin))
            return Result.Fail("Enter the current PIN.");
        if (string.IsNullOrEmpty(request.NewPin))
            return Result.Fail("Enter the new PIN.");
        if (request.NewPin != request.NewPin.Trim())
            return Result.Fail("PIN cannot contain surrounding spaces.");

        var result = await _members.ChangePinAsync(
            request.CardNo.Trim(),
            LegacyPasswordHasher.Hash(request.CurrentPin),
            LegacyPasswordHasher.Hash(request.NewPin));
        return result.Saved ? Result.Success(result.Message) : Result.Fail(result.Message);
    }
}
