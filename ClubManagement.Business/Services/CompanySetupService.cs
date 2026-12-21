using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Company Setup: legacy FrmCompanyInformation (same rules and messages), plus the menu sync
/// that copies the code menu list (BackOfficeMenus) into FB_UserMenu.
/// </summary>
public class CompanySetupService : ICompanySetupService
{
    private readonly ICompanyRepository _companies;
    private readonly IUserMenuRepository _menus;

    public CompanySetupService(ICompanyRepository companies, IUserMenuRepository menus)
    {
        _companies = companies;
        _menus = menus;
    }

    public async Task<CompanyInfoDto> GetCompanyAsync() => await _companies.GetAsync() ?? new CompanyInfoDto();

    public async Task<Result> SaveCompanyAsync(CompanyInfoDto company)
    {
        var trimmed = new CompanyInfoDto
        {
            CompanyName = company.CompanyName?.Trim() ?? string.Empty,
            CompanyAddress = company.CompanyAddress?.Trim() ?? string.Empty,
            VATRegNo = company.VATRegNo?.Trim() ?? string.Empty,
            OwnerInfo = company.OwnerInfo?.Trim() ?? string.Empty
        };

        if (trimmed.CompanyName.Length == 0)
        {
            return Result.Fail("Company Name is Required...");
        }
        if (trimmed.CompanyAddress.Length == 0)
        {
            return Result.Fail("Company Address is Required...");
        }

        await _companies.SaveAsync(trimmed);
        return Result.Success("Saved Successfully...");
    }

    public async Task<Result<string>> SetLogoAsync(string? imageUrl)
    {
        var current = await _companies.GetAsync();
        if (current is null || !await _companies.SetImageUrlAsync(imageUrl))
        {
            return Result<string>.Fail("Save the company information first, then add the logo.");
        }
        var result = Result<string>.Success(current.ImageUrl);
        result.Messages.Add(imageUrl is null ? "Logo removed." : "Logo saved.");
        return result;
    }

    public async Task<Result<MenuSyncResponse>> PreviewMenuSyncAsync()
    {
        var errors = BackOfficeMenus.Validate(BackOfficeMenus.All);
        if (errors.Count > 0)
        {
            return Result<MenuSyncResponse>.Fail(string.Join("\n", errors));
        }

        var plan = Compare(BackOfficeMenus.All, await _menus.GetMenusAsync());
        return Result<MenuSyncResponse>.Success(new MenuSyncResponse { Items = plan.Items });
    }

    public async Task<Result<MenuSyncResponse>> SyncMenusAsync(string userId)
    {
        var errors = BackOfficeMenus.Validate(BackOfficeMenus.All);
        if (errors.Count > 0)
        {
            return Result<MenuSyncResponse>.Fail(string.Join("\n", errors));
        }

        var plan = Compare(BackOfficeMenus.All, await _menus.GetMenusAsync());
        if (plan.Inserts.Count + plan.Updates.Count + plan.Deactivates.Count > 0)
        {
            await _menus.SyncMenusAsync(plan.Inserts, plan.Updates, plan.Deactivates, userId);
        }

        // After writing, every code menu is up to date and the removed ones are inactive (no longer listed).
        var after = Compare(BackOfficeMenus.All, await _menus.GetMenusAsync());
        var response = new MenuSyncResponse
        {
            Items = after.Items,
            Inserted = plan.Inserts.Count,
            Updated = plan.Updates.Count,
            Deactivated = plan.Deactivates.Count
        };

        var message = response.Inserted + response.Updated + response.Deactivated == 0
            ? "Menus are already up to date."
            : $"Menu sync complete: {response.Inserted} added, {response.Updated} updated, {response.Deactivated} deactivated.";
        var result = Result<MenuSyncResponse>.Success(response);
        result.Messages.Add(message);
        return result;
    }

    private sealed class SyncPlan
    {
        public List<MenuSyncItem> Items { get; } = new();
        public List<MenuDefinition> Inserts { get; } = new();
        public List<MenuDefinition> Updates { get; } = new();
        public List<int> Deactivates { get; } = new();
    }

    /// <summary>
    /// New: in code, not in the table. Changed: in both, but a field differs or the row is inactive.
    /// Removed: active in the table, no longer in code (it is deactivated, never deleted, and its MenuId is not reused).
    /// </summary>
    private static SyncPlan Compare(IReadOnlyList<MenuDefinition> code, List<UserMenuRow> rows)
    {
        var plan = new SyncPlan();
        var byId = rows.ToDictionary(r => r.MenuId);

        foreach (var m in code)
        {
            string status;
            if (!byId.TryGetValue(m.MenuId, out var row))
            {
                status = MenuSyncStatus.New;
                plan.Inserts.Add(m);
            }
            else if (!row.IsActive
                     || row.ParentId != m.ParentId
                     || row.MenuName != m.MenuName
                     || (row.MenuGroup ?? string.Empty) != m.MenuGroup
                     || (row.Route ?? string.Empty) != m.Route
                     || row.Serial != m.Serial)
            {
                status = MenuSyncStatus.Changed;
                plan.Updates.Add(m);
            }
            else
            {
                status = MenuSyncStatus.UpToDate;
            }

            plan.Items.Add(new MenuSyncItem
            {
                MenuId = m.MenuId,
                ParentId = m.ParentId,
                MenuName = m.MenuName,
                MenuGroup = m.MenuGroup,
                Route = m.Route,
                Serial = m.Serial,
                Status = status
            });
        }

        var codeIds = code.Select(m => m.MenuId).ToHashSet();
        foreach (var row in rows.Where(r => r.IsActive && !codeIds.Contains(r.MenuId)))
        {
            plan.Deactivates.Add(row.MenuId);
            plan.Items.Add(new MenuSyncItem
            {
                MenuId = row.MenuId,
                ParentId = row.ParentId,
                MenuName = row.MenuName,
                MenuGroup = row.MenuGroup ?? string.Empty,
                Route = row.Route ?? string.Empty,
                Serial = row.Serial,
                Status = MenuSyncStatus.Removed
            });
        }

        plan.Items.Sort((a, b) => a.MenuId.CompareTo(b.MenuId));
        return plan;
    }
}
