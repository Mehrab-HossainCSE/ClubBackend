using ClubManagement.Business.FrontOffice;
using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.FrontOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

public class FrontOfficeService : IFrontOfficeService
{
    private readonly IFrontOfficeRepository _repo;
    private readonly TimeProvider _clock;

    public FrontOfficeService(IFrontOfficeRepository repo, TimeProvider clock)
    {
        _repo = repo;
        _clock = clock;
    }

    private DateTime Now => _clock.GetLocalNow().DateTime;

    // frmAreaSelection: waiter name and reprint permission of the signed-in user (CLWaiterSetup.FindByName).
    // The development super user is not a waiter: its own name, and every permission.
    public async Task<AreaSelectionResponse> GetAreaSelectionAsync(string userId, string userName, bool isSuperUser = false)
    {
        var waiter = isSuperUser ? null : await _repo.FindWaiterByLoginAsync(userId);
        return new AreaSelectionResponse
        {
            WaiterName = waiter?.WaiterName ?? userName,
            CanReprint = isSuperUser || string.Equals(waiter?.IsReprintPermission?.Trim(), "Y", StringComparison.OrdinalIgnoreCase),
            Areas = await _repo.GetAreasAsync(),
            ServiceTypes = await _repo.GetServiceTypesAsync()
        };
    }

    public async Task<List<TableDto>> GetTablesAsync(decimal areaId)
    {
        var rows = await _repo.GetTablesAsync(areaId);
        return rows.Select(t => new TableDto
        {
            TableId = t.TableID,
            TableName = t.TableName ?? string.Empty,
            NoOfChair = t.NoOfChair ?? 0,
            Booked = t.Booked ?? 0,
            Free = t.Free ?? 0
        }).ToList();
    }

    public async Task<List<ChairDto>> GetChairsAsync(decimal tableId)
    {
        var rows = await _repo.GetChairsAsync(tableId);
        return rows.Select(c => new ChairDto { ChairId = c.ChairId, ChairName = c.ChairName ?? string.Empty, IsBooked = c.IsBooked }).ToList();
    }

    // frmMemberSelection: "This Chair is Booked. Do you want to complete last order and release Chair?"
    public async Task<Result> ReleaseChairAsync(decimal chairId)
    {
        await _repo.ReleaseChairAsync(chairId);
        return Result.Success();
    }

    // frmMemberSelection.txtMemberCardNo_KeyDown + CustomerRepositories.SelectMemberByCardNo
    public async Task<List<MemberDto>> FindMembersAsync(string card)
    {
        if (string.IsNullOrWhiteSpace(card)) return new List<MemberDto>();
        var rows = await _repo.FindMembersAsync(FrontOfficeRules.PadCard(card), Now);
        var result = new List<MemberDto>();
        foreach (var m in rows)
        {
            result.Add(new MemberDto
            {
                PrvCusID = m.PrvCusID,
                CardNo = m.CardNo,
                MembershipNo = m.MembershipNo ?? string.Empty,
                CusName = m.CusName ?? string.Empty,
                CusCategory = m.CusCategory ?? string.Empty,
                Balance = Math.Round(await _repo.GetBalanceAsync(m.PrvCusID), 0, MidpointRounding.AwayFromZero),
                CreditLimit = Math.Round(m.CreditLimit ?? 0, 0, MidpointRounding.AwayFromZero),
                TodaysSale = await _repo.GetTodaysSaleAsync(m.PrvCusID),
                HasPhoto = m.HasPhoto
            });
        }
        return result;
    }

    public Task<byte[]?> GetMemberPhotoAsync(string prvCusId) => _repo.GetMemberPhotoAsync(prvCusId);

    public async Task<Result<MenuResponse>> GetMenuAsync(int serviceChargeId)
    {
        var serviceType = (await _repo.GetServiceTypesAsync()).FirstOrDefault(s => s.Id == serviceChargeId);
        if (serviceType == null) return Result<MenuResponse>.Fail("Select a service type.");

        var menu = await MenuSnapshot.LoadAsync(_repo);
        var itemOptions = menu.ItemOptions;

        var response = new MenuResponse
        {
            Categories = await _repo.GetCategoriesAsync(),
            Items = menu.Items.Values.OrderBy(i => i.Item_name, StringComparer.OrdinalIgnoreCase).Select(i => new MenuItem
            {
                ItemId = i.Item_id,
                CategoryId = i.Item_CategoryId.Trim(),
                ItemName = i.Item_name,
                RegularPrice = i.Item_RegularPrice ?? 0,
                HappyHourPrice = i.Item_HHPrice ?? 0,
                HappyHourApplicable = i.HHApplicable == "Y",
                OptionsPriced = i.IsOptionsPrice == "Y",
                HasOptions = i.IsOptionsAvailable == "Y",
                VatPercent = i.VatPercent ?? 0,
                SdPercent = i.SDPercent ?? 0,
                HasImage = i.HasImage
            }).ToList(),
            OptionGroups = menu.Groups.Select(g => new MenuOptionGroup
            {
                ItemId = g.Item_id,
                GroupName = g.GroupName,
                MinOption = g.MinOption,
                MaxOption = g.MaxOption,
                OptionIds = itemOptions
                    .Where(io => string.Equals(io.Item_id, g.Item_id, StringComparison.OrdinalIgnoreCase) && string.Equals(io.GroupName, g.GroupName, StringComparison.OrdinalIgnoreCase))
                    .Select(io => io.OptionsID).ToList()
            }).ToList(),
            Options = menu.Options.Values.Select(o => new MenuOption
            {
                OptionsId = o.OptionsID,
                OptionsName = o.OptionsName ?? string.Empty,
                RegularPrice = o.RegularPrice ?? 0,
                HappyHourPrice = o.HHPrice ?? 0,
                Vat = o.Vat ?? 0,
                Sd = o.SD ?? 0
            }).ToList(),
            Addons = menu.Addons.Values.Select(a => new MenuAddon
            {
                AddonsId = a.AddonsID,
                AddonsName = a.AddonsName ?? string.Empty,
                Price = a.AddonsPrice ?? 0,
                Vat = a.Vat ?? 0,
                Sd = a.SD ?? 0
            }).OrderBy(a => a.AddonsName, StringComparer.OrdinalIgnoreCase).ToList(),
            Instructions = menu.Instructions,
            Kitchens = await _repo.GetKitchensAsync(),
            HappyHourStart = (menu.Config?.HH_Start?.TimeOfDay ?? TimeSpan.Zero).ToString(@"hh\:mm\:ss"),
            HappyHourEnd = (menu.Config?.HH_End?.TimeOfDay ?? TimeSpan.Zero).ToString(@"hh\:mm\:ss"),
            ComplimentaryCategoryId = FrontOfficeRules.ComplimentaryCategoryId,
            ServiceChargePercent = serviceType.ServiceChargePercent,
            GlobalServiceChargePercent = await _repo.GetGlobalServiceChargePercentAsync(),
            ServerTime = Now
        };
        return Result<MenuResponse>.Success(response);
    }

    public Task<byte[]?> GetItemImageAsync(string itemId) => _repo.GetItemImageAsync(itemId);
    public Task<byte[]?> GetCategoryImageAsync(string categoryId) => _repo.GetCategoryImageAsync(categoryId);

    // SalesNewMenuUI.SubmitMemberRequest: "Member is not attend. Do you want to Make the member Attend?" → Yes
    public async Task<Result> MarkAttendanceAsync(string prvCusId)
    {
        var member = await _repo.GetActiveMemberAsync(prvCusId);
        if (member == null) return Result.Fail("Select a Member");
        var now = Now;
        if (!await _repo.HasAttendanceAsync(member.CardNo, now))
        {
            await _repo.InsertAttendanceAsync(member.CardNo, now);
        }
        return Result.Success();
    }
}
