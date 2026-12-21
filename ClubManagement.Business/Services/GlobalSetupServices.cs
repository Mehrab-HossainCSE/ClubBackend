using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

// The last Global Setup menus. Each follows its legacy form's fields and messages; Delete shows only to users
// with delete permission (UsersSM.isDeletePermission), as in every one of these legacy forms.
// Added on the web, as on the earlier setup pages: names are unique, and a record still in use is not deleted.

/// <summary>Area Setup: legacy frmAreaSetup. The printer may be empty, as legacy.</summary>
public class AreaService : IAreaService
{
    private const string NotFound = "This area was not found. Reload the page and try again.";
    private readonly IAreaRepository _areas;
    private readonly IUserPermissionRepository _permissions;

    public AreaService(IAreaRepository areas, IUserPermissionRepository permissions)
    {
        _areas = areas;
        _permissions = permissions;
    }

    public async Task<AreasResponse> GetAsync(string userId, bool isSuperUser) => new()
    {
        Areas = await _areas.GetAllAsync(),
        PrinterNames = await _areas.GetPrinterNamesAsync(),
        CanDelete = await DeleteRight.HasAsync(_permissions, userId, isSuperUser)
    };

    public async Task<Result<AreaSetupDto>> SaveAsync(SaveAreaRequest request)
    {
        var problem = SetupRules.CheckLength(request.Name, 100, "Area name", out var name)
                      ?? SetupRules.CheckLength(request.PrinterName, 500, "Printer name", out _);
        var printer = request.PrinterName?.Trim() ?? string.Empty;
        if (name.Length == 0)
            problem = "Please Input Area Name";
        if (problem is not null)
            return Result<AreaSetupDto>.Fail(problem);

        SetupSaveStatus status;
        int id;
        if (request.Id is > 0)
        {
            id = request.Id.Value;
            status = await _areas.UpdateAsync(id, name, printer);
        }
        else
        {
            (status, id) = await _areas.InsertAsync(name, printer);
        }

        return status switch
        {
            SetupSaveStatus.Saved => SetupRules.Saved(new AreaSetupDto { Id = id, Name = name, PrinterName = printer }, "Data Saved Successfully"),
            SetupSaveStatus.NameExists => Result<AreaSetupDto>.Fail($"An area named \"{name}\" already exists."),
            _ => Result<AreaSetupDto>.Fail(NotFound)
        };
    }

    public async Task<Result> DeleteAsync(int id, string userId, bool isSuperUser)
    {
        if (!await DeleteRight.HasAsync(_permissions, userId, isSuperUser))
            return Result.Fail(DeleteRight.Denied);

        var name = await _areas.GetNameAsync(id);
        if (name is null)
            return Result.Fail(NotFound);

        var usage = await _areas.GetUsageAsync(id);
        if (usage.Count > 0)
            return Result.Fail($"\"{name}\" is in use and can't be deleted: {SetupRules.UsageText(usage)}.");

        return await _areas.DeleteAsync(id) ? Result.Success("Data Deleted Successfully") : Result.Fail(NotFound);
    }
}

/// <summary>
/// Table Setup: legacy frmTableSetup. Saving makes the table's chairs 1..NoOfChair, as legacy; here only when the
/// count changes, and never while a chair of the table is booked (the Front Office would lose the booking).
/// </summary>
public class DiningTableService : IDiningTableService
{
    private const string NotFound = "This table was not found. Reload the page and try again.";
    private readonly IDiningTableRepository _tables;
    private readonly IUserPermissionRepository _permissions;

    public DiningTableService(IDiningTableRepository tables, IUserPermissionRepository permissions)
    {
        _tables = tables;
        _permissions = permissions;
    }

    public async Task<DiningTablesResponse> GetAsync(string userId, bool isSuperUser) => new()
    {
        Tables = await _tables.GetAllAsync(),
        Areas = await _tables.GetAreasAsync(),
        CanDelete = await DeleteRight.HasAsync(_permissions, userId, isSuperUser)
    };

    public async Task<Result<DiningTableDto>> SaveAsync(SaveDiningTableRequest request)
    {
        var problem = SetupRules.CheckLength(request.Name, 250, "Table name", out var name);
        if (request.AreaId <= 0)
            problem = "Select the area.";
        else if (name.Length == 0)
            problem = "Enter the table name.";
        else if (request.NoOfChair is null or < 1 or > 100)
            problem = "Number of chairs must be a whole number from 1 to 100.";
        if (problem is not null)
            return Result<DiningTableDto>.Fail(problem);

        var chairs = request.NoOfChair!.Value;
        DiningTableSaveStatus status;
        int id;
        if (request.Id is > 0)
        {
            id = request.Id.Value;
            status = await _tables.UpdateAsync(id, request.AreaId, name, chairs);
        }
        else
        {
            (status, id) = await _tables.InsertAsync(request.AreaId, name, chairs);
        }

        return status switch
        {
            DiningTableSaveStatus.Saved => SetupRules.Saved(
                new DiningTableDto { Id = id, AreaId = request.AreaId, Name = name, NoOfChair = chairs }, "Data Saved Successfully"),
            DiningTableSaveStatus.NameExists => Result<DiningTableDto>.Fail($"This area already has a table named \"{name}\"."),
            DiningTableSaveStatus.AreaNotFound => Result<DiningTableDto>.Fail("This area was not found. Reload the page and try again."),
            DiningTableSaveStatus.ChairsBooked => Result<DiningTableDto>.Fail(
                "Chairs of this table are booked right now, so the number of chairs can't change. Try again when they are free."),
            _ => Result<DiningTableDto>.Fail(NotFound)
        };
    }

    public async Task<Result> DeleteAsync(int id, string userId, bool isSuperUser)
    {
        if (!await DeleteRight.HasAsync(_permissions, userId, isSuperUser))
            return Result.Fail(DeleteRight.Denied);

        var name = await _tables.GetNameAsync(id);
        if (name is null)
            return Result.Fail(NotFound);

        var booked = await _tables.GetBookedChairsAsync(id);
        if (booked > 0)
            return Result.Fail($"\"{name}\" has {booked} booked chair{(booked == 1 ? "" : "s")} and can't be deleted now.");

        return await _tables.DeleteAsync(id)
            ? Result.Success("Data Deleted Successfully")
            : Result.Fail($"\"{name}\" couldn't be deleted: a chair was just booked or the table is gone. Reload the page and try again.");
    }
}

/// <summary>Comments Setup: legacy FrmCookingInstruction (CookInstruction).</summary>
public class CommentService : ICommentService
{
    private const string NotFound = "This comment was not found. Reload the page and try again.";
    private readonly ICommentRepository _comments;
    private readonly IUserPermissionRepository _permissions;

    public CommentService(ICommentRepository comments, IUserPermissionRepository permissions)
    {
        _comments = comments;
        _permissions = permissions;
    }

    public async Task<CommentsResponse> GetAsync(string userId, bool isSuperUser) => new()
    {
        Comments = await _comments.GetAllAsync(),
        CanDelete = await DeleteRight.HasAsync(_permissions, userId, isSuperUser)
    };

    public async Task<Result<CommentDto>> SaveAsync(SaveCommentRequest request)
    {
        var problem = SetupRules.CheckLength(request.Instruction, 500, "Comment", out var text);
        if (text.Length == 0)
            problem = "Instruction is Empty!";
        if (problem is not null)
            return Result<CommentDto>.Fail(problem);

        var isUpdate = request.Id is > 0;
        SetupSaveStatus status;
        int id;
        if (isUpdate)
        {
            id = request.Id!.Value;
            status = await _comments.UpdateAsync(id, text);
        }
        else
        {
            (status, id) = await _comments.InsertAsync(text);
        }

        return status switch
        {
            SetupSaveStatus.Saved => SetupRules.Saved(new CommentDto { Id = id, Instruction = text },
                isUpdate ? "Update Instruction Successfully" : "Instruction Saved Successfully"),
            SetupSaveStatus.NameExists => Result<CommentDto>.Fail("This comment already exists."),
            _ => Result<CommentDto>.Fail(NotFound)
        };
    }

    public async Task<Result> DeleteAsync(int id, string userId, bool isSuperUser)
    {
        if (!await DeleteRight.HasAsync(_permissions, userId, isSuperUser))
            return Result.Fail(DeleteRight.Denied);
        if (await _comments.GetTextAsync(id) is null)
            return Result.Fail(NotFound);
        return await _comments.DeleteAsync(id) ? Result.Success("Data Deleted Successfully") : Result.Fail(NotFound);
    }
}

/// <summary>
/// Service Charge: legacy frmServiceCharge. Title, charge and VAT are all required, as legacy.
/// The SSummary trigger (prevent_insert) refuses a Dine In bill (id 1) with no service charge and a Take Away
/// bill (id 2) with one, so those two keep a charge above 0 and exactly 0, and are never deleted.
/// Legacy's Delete never deleted anything (its id was never set); here it works, for types no bill uses.
/// </summary>
public class ServiceChargeService : IServiceChargeService
{
    public const int DineInId = 1;
    public const int TakeAwayId = 2;
    private const int UserMax = 50;   // CreatedBy
    private const string NotFound = "This service type was not found. Reload the page and try again.";

    private readonly IServiceChargeRepository _charges;
    private readonly IUserPermissionRepository _permissions;

    public ServiceChargeService(IServiceChargeRepository charges, IUserPermissionRepository permissions)
    {
        _charges = charges;
        _permissions = permissions;
    }

    public async Task<ServiceChargesResponse> GetAsync(string userId, bool isSuperUser) => new()
    {
        ServiceCharges = await _charges.GetAllAsync(),
        CanDelete = await DeleteRight.HasAsync(_permissions, userId, isSuperUser)
    };

    public async Task<Result<ServiceChargeDto>> SaveAsync(SaveServiceChargeRequest request, string userId)
    {
        var problem = SetupRules.CheckLength(request.Name, 50, "Title", out var name);
        if (name.Length == 0)
            problem = "Enter the title.";
        problem ??= request.ChargePercent is null ? "Enter the service charge percent." : Percent(request.ChargePercent, "Service charge percent");
        problem ??= request.VatPercent is null ? "Enter the VAT percent." : Percent(request.VatPercent, "VAT percent");
        if (problem is null && request.Id == DineInId && request.ChargePercent == 0)
            problem = "Dine In must keep a service charge above 0: dine-in bills without one are refused.";
        if (problem is null && request.Id == TakeAwayId && request.ChargePercent != 0)
            problem = "Take Away must keep a service charge of 0: take-away bills with one are refused.";
        if (problem is not null)
            return Result<ServiceChargeDto>.Fail(problem);

        var charge = new ServiceChargeDto
        {
            Id = request.Id ?? 0,
            Name = name,
            ChargePercent = request.ChargePercent!.Value,
            VatPercent = request.VatPercent!.Value
        };
        var isUpdate = charge.Id > 0;
        SetupSaveStatus status;
        if (isUpdate)
        {
            status = await _charges.UpdateAsync(charge);
        }
        else
        {
            (status, var id) = await _charges.InsertAsync(charge, SetupRules.FitUser(userId, UserMax));
            charge.Id = id;
        }

        return status switch
        {
            SetupSaveStatus.Saved => SetupRules.Saved(charge, isUpdate ? "Data Updated Successfully" : "Data Saved Successfully"),
            SetupSaveStatus.NameExists => Result<ServiceChargeDto>.Fail($"A service type named \"{name}\" already exists."),
            _ => Result<ServiceChargeDto>.Fail(NotFound)
        };
    }

    public async Task<Result> DeleteAsync(int id, string userId, bool isSuperUser)
    {
        if (!await DeleteRight.HasAsync(_permissions, userId, isSuperUser))
            return Result.Fail(DeleteRight.Denied);

        var name = await _charges.GetNameAsync(id);
        if (name is null)
            return Result.Fail(NotFound);
        if (id is DineInId or TakeAwayId)
            return Result.Fail($"\"{name}\" is used by every new order and can't be deleted.");

        var usage = await _charges.GetUsageAsync(id);
        if (usage.Count > 0)
            return Result.Fail($"\"{name}\" is in use and can't be deleted: {SetupRules.UsageText(usage)}.");

        return await _charges.DeleteAsync(id) ? Result.Success("Data Deleted Successfully") : Result.Fail(NotFound);
    }

    /// <summary>decimal(18,2): 0 to 100, at most 2 decimals.</summary>
    private static string? Percent(decimal? value, string label)
    {
        var problem = SetupRules.CheckPercent(value, label, out var percent);
        return problem ?? (decimal.Round(percent, 2) != percent ? $"{label} can have at most 2 decimal places." : null);
    }
}

/// <summary>Void Reason: legacy frmVoidReason.</summary>
public class VoidReasonSetupService : IVoidReasonSetupService
{
    private const int UserMax = 50;   // CreateBy / UpdateBy
    private const string NotFound = "This void reason was not found. Reload the page and try again.";
    private readonly IVoidReasonSetupRepository _reasons;
    private readonly IUserPermissionRepository _permissions;

    public VoidReasonSetupService(IVoidReasonSetupRepository reasons, IUserPermissionRepository permissions)
    {
        _reasons = reasons;
        _permissions = permissions;
    }

    public async Task<VoidReasonsResponse> GetAsync(string userId, bool isSuperUser) => new()
    {
        Reasons = await _reasons.GetAllAsync(),
        CanDelete = await DeleteRight.HasAsync(_permissions, userId, isSuperUser)
    };

    public async Task<Result<VoidReasonSetupDto>> SaveAsync(SaveVoidReasonRequest request, string userId)
    {
        var problem = SetupRules.CheckLength(request.Reason, 500, "Reason", out var reason);
        if (reason.Length == 0)
            problem = "Reason is required";
        if (problem is not null)
            return Result<VoidReasonSetupDto>.Fail(problem);

        var user = SetupRules.FitUser(userId, UserMax);
        var isUpdate = request.Id is > 0;
        SetupSaveStatus status;
        int id;
        if (isUpdate)
        {
            id = request.Id!.Value;
            status = await _reasons.UpdateAsync(id, reason, user);
        }
        else
        {
            (status, id) = await _reasons.InsertAsync(reason, user);
        }

        return status switch
        {
            SetupSaveStatus.Saved => SetupRules.Saved(new VoidReasonSetupDto { Id = id, Reason = reason },
                isUpdate ? "Update Successfully" : "Saved Successfully"),
            SetupSaveStatus.NameExists => Result<VoidReasonSetupDto>.Fail("This void reason already exists."),
            _ => Result<VoidReasonSetupDto>.Fail(NotFound)
        };
    }

    public async Task<Result> DeleteAsync(int id, string userId, bool isSuperUser)
    {
        if (!await DeleteRight.HasAsync(_permissions, userId, isSuperUser))
            return Result.Fail(DeleteRight.Denied);
        if (await _reasons.GetReasonAsync(id) is null)
            return Result.Fail(NotFound);
        return await _reasons.DeleteAsync(id) ? Result.Success("Item Deleted Successfully") : Result.Fail(NotFound);
    }
}

/// <summary>
/// QB Accounts Setup: legacy frmSorolOrQuickBook opens QuickBooks (frmQBAccountsSetup) or SOROL
/// (frmSorolAccountIntegrationSetup); every field is optional, as legacy.
/// </summary>
public class AccountsSetupService : IAccountsSetupService
{
    private readonly IAccountsSetupRepository _accounts;

    public AccountsSetupService(IAccountsSetupRepository accounts)
    {
        _accounts = accounts;
    }

    public async Task<AccountsSetupResponse> GetAsync(AccountsSystem system)
    {
        var values = await _accounts.GetAsync(system);
        string Value(string column) => values.TryGetValue(column, out var v) ? v : string.Empty;
        return new AccountsSetupResponse
        {
            System = system,
            Groups = AccountsLayout.For(system).Select(g => new AccountGroupDto
            {
                Name = g.Name,
                Accounts = g.Accounts.Select(a => new AccountFieldDto
                {
                    Key = a.Key,
                    Label = a.Label,
                    Code = Value(a.Key + "Code"),
                    Title = Value(a.Key + "Title")
                }).ToList()
            }).ToList()
        };
    }

    public async Task<Result> SaveAsync(AccountsSetupDto request)
    {
        if (!Enum.IsDefined(request.System))
            return Result.Fail("Choose QuickBooks or SOROL.");

        var known = AccountsLayout.For(request.System).SelectMany(g => g.Accounts).ToDictionary(a => a.Key, StringComparer.OrdinalIgnoreCase);
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var account in request.Accounts ?? new List<AccountCodeDto>())
        {
            if (account is null || !known.TryGetValue(account.Key ?? string.Empty, out var field))
                return Result.Fail("Reload the page and try again.");

            var problem = SetupRules.CheckLength(account.Code, AccountsLayout.CodeMax, $"{field.Label}: code", out var code)
                          ?? SetupRules.CheckLength(account.Title, AccountsLayout.TitleMax, $"{field.Label}: title", out _);
            if (problem is not null)
                return Result.Fail(problem);

            values[field.Key + "Code"] = code;
            values[field.Key + "Title"] = account.Title?.Trim() ?? string.Empty;
        }

        // Accounts the request leaves out keep their stored value.
        var stored = await _accounts.GetAsync(request.System);
        foreach (var (column, value) in stored)
            values.TryAdd(column, value);

        await _accounts.SaveAsync(request.System, values);
        return Result.Success("Data Saved Successfully");
    }
}

/// <summary>UsersSM.isDeletePermission, as the legacy forms read it; the dev super user always may.</summary>
internal static class DeleteRight
{
    public const string Denied = "Permission Deny";

    public static async Task<bool> HasAsync(IUserPermissionRepository permissions, string userId, bool isSuperUser) =>
        isSuperUser || await permissions.HasDeletePermissionAsync(userId);
}
