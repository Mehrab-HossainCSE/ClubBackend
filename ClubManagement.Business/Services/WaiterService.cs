using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Waiter Setup: legacy frmWaiterSetup, with its messages and its order of checks.
/// Agreed for the web: the password is never sent to the browser (an empty one on update keeps the stored one),
/// login names are unique like waiter names, and a waiter that bills or sale lines refer to is not deleted.
/// Passwords stay plain text in WaiterSetup, as the desktop and the web login compare them.
/// </summary>
public class WaiterService : IWaiterService
{
    private const string DefaultWaiterId = "9999";
    private const string NotFound = "This waiter was not found. Reload the page and try again.";

    private readonly IWaiterRepository _waiters;
    private readonly IUserPermissionRepository _permissions;

    public WaiterService(IWaiterRepository waiters, IUserPermissionRepository permissions)
    {
        _waiters = waiters;
        _permissions = permissions;
    }

    public async Task<WaitersResponse> GetAsync(string userId, bool isSuperUser) => new()
    {
        Waiters = await _waiters.GetAllAsync(),
        CanDelete = await CanDeleteAsync(userId, isSuperUser)
    };

    public async Task<Result<WaiterDto>> SaveAsync(SaveWaiterRequest request)
    {
        var waiter = new WaiterDto
        {
            Id = request.Id?.Trim() ?? string.Empty,
            LogInName = request.LogInName?.Trim() ?? string.Empty,
            Name = request.Name?.Trim() ?? string.Empty,
            Address = request.Address?.Trim() ?? string.Empty,
            Phone = request.Phone?.Trim() ?? string.Empty,
            IsActive = request.IsActive,
            IsVoidPermission = request.IsVoidPermission,
            IsReprintPermission = request.IsReprintPermission
        };
        // Passwords are kept exactly as typed (legacy did not trim them).
        var password = request.Password ?? string.Empty;
        var confirm = request.ConfirmPassword ?? string.Empty;
        var isNew = waiter.Id.Length == 0;

        var problem = new[]
        {
            waiter.LogInName.Length == 0 ? "Enter Waiter LogIn Name" : null,
            waiter.Name.Length == 0 ? "Enter Waiter Name" : null,
            TooLong(waiter.LogInName, 50, "Login name"),
            TooLong(waiter.Name, 250, "Waiter name"),
            TooLong(waiter.Address, 500, "Address"),
            TooLong(waiter.Phone, 50, "Phone"),
            TooLong(password, 255, "Password"),
            isNew && password.Length == 0 ? "Password Is Empty" : null,
            password != confirm ? "Password is not Match" : null
        }.FirstOrDefault(p => p is not null);
        if (problem is not null)
            return Result<WaiterDto>.Fail(problem);

        WaiterSaveStatus status;
        if (isNew)
        {
            (status, var id) = await _waiters.InsertAsync(waiter, password);
            waiter.Id = id;
        }
        else
        {
            status = await _waiters.UpdateAsync(waiter, password.Length == 0 ? null : password);
        }

        return status switch
        {
            WaiterSaveStatus.Saved => Saved(waiter),
            WaiterSaveStatus.NameExists => Result<WaiterDto>.Fail("Waiter Name already exist"),
            WaiterSaveStatus.LogInNameExists => Result<WaiterDto>.Fail("Waiter LogIn Name already exist"),
            WaiterSaveStatus.PasswordEmpty => Result<WaiterDto>.Fail("Password Is Empty"),
            WaiterSaveStatus.NoIdLeft => Result<WaiterDto>.Fail("No more waiter ids are available (0001 to 9998 are used)."),
            _ => Result<WaiterDto>.Fail(NotFound)
        };
    }

    public async Task<Result> DeleteAsync(string id, string userId, bool isSuperUser)
    {
        if (!await CanDeleteAsync(userId, isSuperUser))
            return Result.Fail("Permission Deny");

        id = id?.Trim() ?? string.Empty;
        if (id.Length == 0 || id == DefaultWaiterId)
            return Result.Fail("No data for delete");

        var name = await _waiters.GetNameAsync(id);
        if (name is null)
            return Result.Fail(NotFound);

        var usage = await _waiters.GetUsageAsync(id);
        if (usage.Count > 0)
        {
            var uses = string.Join(", ", usage.Select(u => $"{u.Count} {u.Label}"));
            return Result.Fail($"\"{name}\" is in use and can't be deleted: {uses}.");
        }

        return await _waiters.DeleteAsync(id)
            ? Result.Success("Data Deleted Successfully")
            : Result.Fail(NotFound);
    }

    /// <summary>Values arrive trimmed, except the password, which is checked as typed.</summary>
    private static string? TooLong(string value, int max, string label) =>
        value.Length > max ? $"{label} can be at most {max} characters." : null;

    private async Task<bool> CanDeleteAsync(string userId, bool isSuperUser) =>
        isSuperUser || await _permissions.HasDeletePermissionAsync(userId);

    private static Result<WaiterDto> Saved(WaiterDto waiter)
    {
        waiter.HasPassword = true;
        var result = Result<WaiterDto>.Success(waiter);
        result.Messages.Add("Data Save Successfully");
        return result;
    }
}
