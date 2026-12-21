using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// User-wise menus, after legacy UserWiseMenuDistribution / BackOfficeUI.GetUserRight, with these changes (approved):
///  - menus come from FB_UserMenu (synced from code), not from a list in the screen's code;
///  - assigned MenuIds are saved in UsersSM.WebMenuIds, so the WinForms UsersMenuIds is untouched;
///  - users with UsersSM.isAdminUser = 'Y' (and the development super user) may open every menu.
/// </summary>
public class UserMenuService : IUserMenuService
{
    private readonly IUserMenuRepository _repository;

    public UserMenuService(IUserMenuRepository repository)
    {
        _repository = repository;
    }

    public async Task<List<MyMenuDto>> GetMyMenusAsync(string userId, bool isSuperUser)
    {
        var access = isSuperUser ? null : await _repository.GetAccessAsync(userId);
        if (isSuperUser || access?.IsAdmin == true)
        {
            // From code, so an admin reaches Company Setup before the first sync.
            var all = BackOfficeMenus.All
                .Select(m => new MyMenuDto { MenuId = m.MenuId, ParentId = m.ParentId, MenuName = m.MenuName, MenuGroup = m.MenuGroup, Route = m.Route })
                .ToList();
            var order = BackOfficeMenus.All.ToDictionary(m => m.MenuId, m => m.Serial);
            var allFolders = BackOfficeMenus.FolderIds(all, m => m.ParentId);
            return WithFolders(all, all.Where(m => !allFolders.Contains(m.MenuId)).Select(m => m.MenuId).ToHashSet(), order);
        }

        var assigned = ParseMenuIds(access?.WebMenuIds);
        if (assigned.Count == 0)
        {
            return new List<MyMenuDto>();
        }

        var rows = (await _repository.GetMenusAsync()).Where(m => m.IsActive).ToList();
        var folders = BackOfficeMenus.FolderIds(rows, m => m.ParentId);
        var codeRoutes = BackOfficeMenus.All.Where(m => !string.IsNullOrWhiteSpace(m.Route)).ToDictionary(m => m.MenuId, m => m.Route);
        var menus = rows
            .Select(m => new MyMenuDto
            {
                MenuId = m.MenuId,
                ParentId = m.ParentId,
                MenuName = m.MenuName,
                MenuGroup = m.MenuGroup ?? string.Empty,
                Route = codeRoutes.TryGetValue(m.MenuId, out var route) ? route : m.Route ?? string.Empty
            })
            .ToList();
        var leaves = assigned.Where(id => !folders.Contains(id)).ToHashSet();
        return WithFolders(menus, leaves, rows.ToDictionary(m => m.MenuId, m => m.Serial));
    }

    /// <summary>
    /// The given menus plus every folder above them, in tree order (Serial). A folder that holds none of them is left out,
    /// and a menu whose folder is missing is shown at the top.
    /// </summary>
    private static List<MyMenuDto> WithFolders(List<MyMenuDto> menus, HashSet<int> leafIds, Dictionary<int, int> serial)
    {
        var byId = menus.ToDictionary(m => m.MenuId);
        var keep = new HashSet<int>();
        foreach (var id in leafIds.Where(byId.ContainsKey))
        {
            int? current = id;
            while (current.HasValue && byId.TryGetValue(current.Value, out var menu) && keep.Add(current.Value))
            {
                current = menu.ParentId;
            }
        }

        return menus
            .Where(m => keep.Contains(m.MenuId))
            .Select(m =>
            {
                if (m.ParentId.HasValue && !keep.Contains(m.ParentId.Value))
                {
                    m.ParentId = null;
                }
                return m;
            })
            .OrderBy(m => serial.GetValueOrDefault(m.MenuId)).ThenBy(m => m.MenuId)
            .ToList();
    }

    public async Task<bool> HasMenuAsync(string userId, bool isSuperUser, int menuId)
    {
        if (isSuperUser)
        {
            return true;
        }

        var access = await _repository.GetAccessAsync(userId);
        if (access == null)
        {
            return false;
        }
        if (access.IsAdmin)
        {
            return true;
        }
        if (!ParseMenuIds(access.WebMenuIds).Contains(menuId))
        {
            return false;
        }

        var menus = await _repository.GetMenusAsync();
        return menus.Any(m => m.MenuId == menuId && m.IsActive);
    }

    public async Task<List<BackOfficeUserDto>> GetUsersAsync()
    {
        var rows = await _repository.GetUsersAsync();
        var activeIds = AssignableIds(await _repository.GetMenusAsync());

        return rows.Select(r => new BackOfficeUserDto
        {
            UserId = r.UserId,
            UserName = r.UserName,
            Designation = r.Designation,
            IsAdmin = r.IsAdmin,
            HasBackOfficeAccess = r.HasBackOfficeAccess,
            AssignedMenuCount = ParseMenuIds(r.WebMenuIds).Count(activeIds.Contains)
        }).ToList();
    }

    public async Task<Result<UserMenusResponse>> GetUserMenusAsync(string userId)
    {
        var user = await _repository.GetUserAsync(userId.Trim());
        if (user == null)
        {
            return Result<UserMenusResponse>.Fail("Please, Select a user id");
        }

        var access = await _repository.GetAccessAsync(user.UserId);
        var all = await _repository.GetMenusAsync();
        var assignable = AssignableIds(all);
        // Folders are left out: they only hold menus in the sidebar and are never assigned.
        var menus = all.Where(m => assignable.Contains(m.MenuId)).ToList();
        var assigned = ParseMenuIds(access?.WebMenuIds);

        return Result<UserMenusResponse>.Success(new UserMenusResponse
        {
            User = user,
            Menus = menus,
            // Only ids of active menus, so a removed page does not show as ticked.
            AssignedMenuIds = menus.Where(m => assigned.Contains(m.MenuId)).Select(m => m.MenuId).ToList()
        });
    }

    public async Task<Result> SaveUserMenusAsync(SaveUserMenusRequest request)
    {
        var userId = request.UserId?.Trim() ?? string.Empty;
        if (userId.Length == 0)
        {
            return Result.Fail("Please, Select a user id");
        }

        var rows = await _repository.GetMenusAsync();
        var activeIds = AssignableIds(rows);
        var folders = BackOfficeMenus.FolderIds(rows.Where(m => m.IsActive), m => m.ParentId);
        var folderPicked = request.MenuIds.Where(folders.Contains).Distinct().ToList();
        if (folderPicked.Count > 0)
        {
            return Result.Fail($"Menu {string.Join(", ", folderPicked)} is a folder; assign the menus inside it instead.");
        }

        var unknown = request.MenuIds.Where(id => !activeIds.Contains(id)).Distinct().ToList();
        if (unknown.Count > 0)
        {
            return Result.Fail($"Menu {string.Join(", ", unknown)} is not in the menu list. Run Menu Sync in Company Setup, then try again.");
        }

        var menuIds = string.Join(",", request.MenuIds.Distinct().OrderBy(id => id));
        if (!await _repository.SaveUserMenuIdsAsync(userId, menuIds))
        {
            return Result.Fail("Please, Select a user id");
        }

        // Legacy message, as written in UserWiseMenuDistribution.btnSaveAll_Click.
        return Result.Success("User Permision Saved Successfully");
    }

    /// <summary>Active menus that open a page or will: every active row except the folders.</summary>
    private static HashSet<int> AssignableIds(IEnumerable<UserMenuRow> rows)
    {
        var active = rows.Where(m => m.IsActive).ToList();
        var folders = BackOfficeMenus.FolderIds(active, m => m.ParentId);
        return active.Where(m => !folders.Contains(m.MenuId)).Select(m => m.MenuId).ToHashSet();
    }

    /// <summary>'1,2, 5' -> {1, 2, 5}; anything that is not a number is ignored.</summary>
    public static HashSet<int> ParseMenuIds(string? value)
    {
        var ids = new HashSet<int>();
        if (string.IsNullOrWhiteSpace(value))
        {
            return ids;
        }
        foreach (var part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (int.TryParse(part, out var id) && id > 0)
            {
                ids.Add(id);
            }
        }
        return ids;
    }
}
