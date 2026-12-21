using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

public class MemberCategoryService : IMemberCategoryService
{
    private const int NameMax = 100;
    private readonly IMemberCategoryRepository _categories;

    public MemberCategoryService(IMemberCategoryRepository categories)
    {
        _categories = categories;
    }

    public Task<List<MemberCategoryDto>> GetAsync() => _categories.GetAllAsync();

    public async Task<Result<MemberCategoryDto>> SaveAsync(SaveMemberCategoryRequest request, string userId)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
            return Result<MemberCategoryDto>.Fail("Member category name is required.");
        if (name.Length > NameMax)
            return Result<MemberCategoryDto>.Fail($"Member category name can be at most {NameMax} characters.");

        var numericUserId = int.TryParse(userId, out var parsed) ? parsed : 0;
        var category = new MemberCategoryDto
        {
            Id = request.Id ?? 0,
            Name = name,
            IsActive = request.IsActive,
            IsSubscribed = request.IsSubscribed
        };

        SetupSaveStatus status;
        var id = category.Id;
        if (id > 0)
            status = await _categories.UpdateAsync(category, numericUserId, SetupRules.FitUser(userId, 50));
        else
            (status, id) = await _categories.InsertAsync(category, numericUserId, SetupRules.FitUser(userId, 50));

        if (status == SetupSaveStatus.Saved)
        {
            category.Id = id;
            var result = Result<MemberCategoryDto>.Success(category);
            result.Messages.Add("Member category saved successfully.");
            return result;
        }

        return status == SetupSaveStatus.NameExists
            ? Result<MemberCategoryDto>.Fail($"A member category named \"{name}\" already exists.")
            : Result<MemberCategoryDto>.Fail("This member category was not found. Reload the page and try again.");
    }

    public async Task<Result> DeleteAsync(int id)
    {
        var name = await _categories.GetNameAsync(id);
        if (name is null)
            return Result.Fail("This member category was not found. Reload the page and try again.");

        var usage = await _categories.GetUsageAsync(id);
        if (usage.Count > 0)
            return Result.Fail($"\"{name}\" is in use and can't be deleted: {usage[0].Count} {usage[0].Label}.");

        return await _categories.DeleteAsync(id)
            ? Result.Success("Member category deleted successfully.")
            : Result.Fail("This member category was not found. Reload the page and try again.");
    }
}
