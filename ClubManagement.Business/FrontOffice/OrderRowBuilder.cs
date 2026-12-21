using ClubManagement.Data.Interfaces;
using ClubManagement.Models.FrontOffice;

namespace ClubManagement.Business.FrontOffice;

/// <summary>Menu data read once per request, used to price the order on the server.</summary>
public class MenuSnapshot
{
    public Dictionary<string, ItemRow> Items { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public List<OptionGroupRow> Groups { get; init; } = new();
    public List<ItemOptionRow> ItemOptions { get; init; } = new();
    public Dictionary<string, OptionRow> Options { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, AddonRow> Addons { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public List<CookInstructionDto> Instructions { get; init; } = new();
    public SoftwareConfigRow? Config { get; init; }

    public static async Task<MenuSnapshot> LoadAsync(IFrontOfficeRepository repo)
    {
        // Independent reads, each on its own connection: run them together.
        var itemsTask = repo.GetActiveItemsAsync();
        var optionsTask = repo.GetOptionsAsync();
        var addonsTask = repo.GetAddonsAsync();
        var groupsTask = repo.GetOptionGroupsAsync();
        var itemOptionsTask = repo.GetItemOptionsAsync();
        var instructionsTask = repo.GetInstructionsAsync();
        var configTask = repo.GetSoftwareConfigAsync();
        await Task.WhenAll(itemsTask, optionsTask, addonsTask, groupsTask, itemOptionsTask, instructionsTask, configTask);

        var items = await itemsTask;
        var options = await optionsTask;
        var addons = await addonsTask;
        var snapshot = new MenuSnapshot
        {
            Groups = await groupsTask,
            ItemOptions = await itemOptionsTask,
            Instructions = await instructionsTask,
            Config = await configTask
        };
        foreach (var i in items) snapshot.Items.TryAdd(i.Item_id, i);
        foreach (var o in options) snapshot.Options.TryAdd(o.OptionsID, o);
        foreach (var a in addons) snapshot.Addons.TryAdd(a.AddonsID, a);
        return snapshot;
    }
}

/// <summary>
/// Turns the browser's cart into the rows the desktop keeps in TempSales, with the desktop's prices
/// (SalesNewMenuUI.AddItemToSales, AddItemOptionsToSales, EditItemOptionsToSales, the addons dialog, frmOpenItem)
/// and the desktop's row order (Item_id, ItemSL, insertion order).
/// </summary>
public static class OrderRowBuilder
{
    public static (List<OrderRow>? Rows, string Error) Build(OrderRequest request, MenuSnapshot menu, decimal serviceChargePercent, DateTime now)
    {
        if (request.Lines.Count == 0) return (null, "No Item added");

        var inHappyHour = FrontOfficeRules.InHappyHour(now, menu.Config);
        var rows = new List<OrderRow>();
        var seq = 0;
        var nextSl = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        // A non-option item added twice is one line with a bigger quantity (TempSaleRepositories.Save).
        var plainItemRows = new Dictionary<string, OrderRow>(StringComparer.OrdinalIgnoreCase);
        var openItems = 0;

        foreach (var line in request.Lines)
        {
            OrderRow itemRow;
            ItemRow? item = null;
            var isOpenItem = line.OpenItem != null || line.ItemId == FrontOfficeRules.OpenItemId;

            if (isOpenItem)
            {
                if (line.OpenItem == null) return (null, "Open item details are missing.");
                if (++openItems > 1) return (null, "Can not Create Multiple Open Item for Single Invoice");
                if (line.Options.Count > 0) return (null, "Open item can not have options.");
                // frmOpenItem: VAT/SD 0, typed price, CPU and service charge. Department comes from the Items
                // join when saving, so it is 0 for an open item (reproduced).
                itemRow = new OrderRow
                {
                    ItemId = FrontOfficeRules.OpenItemId,
                    ItemSl = 1,
                    ItemName = line.OpenItem.Name.Trim(),
                    Rpu = line.OpenItem.Price,
                    IsHappyHourPrice = "N",
                    ServiceChargePercent = line.OpenItem.ServiceChargePercent,
                    Cpu = line.OpenItem.Cpu,
                    Qty = line.Qty,
                    CategoryId = null,
                    Department = 0
                };
            }
            else
            {
                if (!menu.Items.TryGetValue(line.ItemId, out item)) return (null, $"Item {line.ItemId} is not available.");

                var hasOptions = item.IsOptionsAvailable == "Y";
                if (!hasOptions && line.Options.Count > 0) return (null, $"{item.Item_name} has no options.");

                if (!hasOptions && plainItemRows.TryGetValue(item.Item_id, out var existing))
                {
                    existing.Qty += line.Qty;
                    if (existing.Instruction.Length == 0) ApplyInstruction(existing, line, menu);
                    if (existing.Priority.Length == 0) existing.Priority = line.Priority ?? string.Empty;
                    var addError = AddAddons(rows, existing, line, menu, serviceChargePercent, ref seq, merge: true);
                    if (addError != null) return (null, addError);
                    continue;
                }

                // R2 item price
                string hh;
                decimal rpu;
                if (item.HHApplicable == "Y")
                {
                    hh = inHappyHour ? "Y" : "N";
                    rpu = item.IsOptionsPrice == "Y" ? 0 : (inHappyHour ? item.Item_HHPrice ?? 0 : item.Item_RegularPrice ?? 0);
                }
                else if (item.HHApplicable == "N")
                {
                    hh = "N";
                    rpu = item.IsOptionsPrice == "Y" ? 0 : item.Item_RegularPrice ?? 0;
                }
                else
                {
                    // Neither Y nor N: the desktop leaves the price at 0.
                    hh = "N";
                    rpu = 0;
                }

                int sl;
                if (hasOptions)
                {
                    sl = nextSl.TryGetValue(item.Item_id, out var last) ? last + 1 : 1;
                    nextSl[item.Item_id] = sl;
                }
                else
                {
                    sl = 1;
                }

                int.TryParse(item.Department, out var department);
                itemRow = new OrderRow
                {
                    ItemId = item.Item_id,
                    ItemSl = sl,
                    ItemName = item.Item_name,
                    Rpu = rpu,
                    IsHappyHourPrice = hh,
                    Vat = item.VatPercent ?? 0,
                    Sd = item.SDPercent ?? 0,
                    ServiceChargePercent = serviceChargePercent,
                    Cpu = item.CPU ?? 0,
                    Qty = line.Qty,
                    CategoryId = item.Item_CategoryId.Trim(),
                    Department = department
                };
                if (!hasOptions) plainItemRows[item.Item_id] = itemRow;
            }

            itemRow.Seq = ++seq;
            itemRow.ChairId = string.Join(",", request.ChairIds.Select(c => c.ToString("0")));
            itemRow.Priority = line.Priority ?? string.Empty;
            ApplyInstruction(itemRow, line, menu);
            rows.Add(itemRow);

            if (item != null && item.IsOptionsAvailable == "Y")
            {
                var optionRows = BuildOptions(line, item, itemRow, menu, serviceChargePercent, out var optionError);
                if (optionError != null) return (null, optionError);

                if (line.OptionsEdited)
                {
                    // Edit deletes and re-inserts the options, so they come after the addons.
                    var addError = AddAddons(rows, itemRow, line, menu, serviceChargePercent, ref seq, merge: false);
                    if (addError != null) return (null, addError);
                    foreach (var o in optionRows) { o.Seq = ++seq; rows.Add(o); }
                    continue;
                }
                foreach (var o in optionRows) { o.Seq = ++seq; rows.Add(o); }
            }

            var error = AddAddons(rows, itemRow, line, menu, serviceChargePercent, ref seq, merge: false);
            if (error != null) return (null, error);
        }

        // SelectAllByUserIDCustomerID: ORDER BY Item_id, ItemSL, TempID
        var ordered = rows
            .OrderBy(r => r.ItemId, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.ItemSl)
            .ThenBy(r => r.Seq)
            .ToList();
        return (ordered, string.Empty);
    }

    private static void ApplyInstruction(OrderRow row, OrderLineRequest line, MenuSnapshot menu)
    {
        var ids = line.InstructionIds.ToHashSet();
        var picked = menu.Instructions.Where(i => ids.Contains(i.Id)).ToList();
        if (picked.Count == 0 && string.IsNullOrWhiteSpace(line.InstructionText)) return;
        var (text, idText) = FrontOfficeRules.BuildInstruction(picked, line.InstructionText);
        row.Instruction = text;
        row.InstructionIds = idText;
    }

    private static List<OrderRow> BuildOptions(OrderLineRequest line, ItemRow item, OrderRow itemRow, MenuSnapshot menu, decimal serviceChargePercent, out string? error)
    {
        error = null;
        var result = new List<OrderRow>();
        var groups = menu.Groups.Where(g => string.Equals(g.Item_id, item.Item_id, StringComparison.OrdinalIgnoreCase)).ToList();
        if (groups.Count == 0)
        {
            error = "No Options Found for this items, please configure options before Sale";
            return result;
        }

        foreach (var chosen in line.Options)
        {
            var valid = menu.ItemOptions.Any(io =>
                string.Equals(io.Item_id, item.Item_id, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(io.GroupName, chosen.GroupName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(io.OptionsID, chosen.OptionsId, StringComparison.OrdinalIgnoreCase));
            if (!valid || !menu.Options.ContainsKey(chosen.OptionsId))
            {
                error = $"Option {chosen.OptionsId} is not available for {item.Item_name}.";
                return result;
            }
        }

        // frmSalesOptionsSelections.btnFinish_Click
        for (var g = 0; g < groups.Count; g++)
        {
            var group = groups[g];
            var selected = line.Options.Where(o => string.Equals(o.GroupName, group.GroupName, StringComparison.OrdinalIgnoreCase)).Sum(o => o.Qty);
            var invalid = group.MinOption == 1 ? selected == 0 || selected > group.MaxOption : selected > group.MaxOption;
            if (invalid)
            {
                error = $"Selection is not valid for Options {g + 1}\nMinimum :{group.MinOption}\nMaximum : {group.MaxOption}\nSelected Value : {selected}";
                return result;
            }

            // options of a group in option-name order, as the dialog lists them
            var groupOptionIds = menu.ItemOptions
                .Where(io => string.Equals(io.Item_id, item.Item_id, StringComparison.OrdinalIgnoreCase) && string.Equals(io.GroupName, group.GroupName, StringComparison.OrdinalIgnoreCase))
                .Select(io => io.OptionsID)
                .ToList();
            foreach (var optionId in groupOptionIds)
            {
                var chosen = line.Options.FirstOrDefault(o => string.Equals(o.GroupName, group.GroupName, StringComparison.OrdinalIgnoreCase) && string.Equals(o.OptionsId, optionId, StringComparison.OrdinalIgnoreCase));
                if (chosen == null) continue;
                var option = menu.Options[optionId];

                // R3: options are always priced; happy-hour price when the item is HH-applicable and in the window.
                // Edit (D5): HH flag of the item line, VAT and SD 0.
                bool hh = line.OptionsEdited ? itemRow.IsHappyHourPrice == "Y" : item.HHApplicable == "Y" && itemRow.IsHappyHourPrice == "Y";
                result.Add(new OrderRow
                {
                    ItemId = item.Item_id,
                    ItemSl = itemRow.ItemSl,
                    OptionsId = option.OptionsID,
                    OptionsGroupName = group.GroupName,
                    ItemName = " - " + option.OptionsName,
                    Rpu = hh ? option.HHPrice ?? 0 : option.RegularPrice ?? 0,
                    IsHappyHourPrice = hh ? "Y" : "N",
                    Vat = line.OptionsEdited ? 0 : option.Vat ?? 0,
                    Sd = line.OptionsEdited ? 0 : option.SD ?? 0,
                    ServiceChargePercent = serviceChargePercent,
                    Cpu = 0,
                    Qty = chosen.Qty,
                    CategoryId = itemRow.CategoryId,
                    Department = itemRow.Department
                });
            }
        }
        return result;
    }

    private static string? AddAddons(List<OrderRow> rows, OrderRow itemRow, OrderLineRequest line, MenuSnapshot menu, decimal serviceChargePercent, ref int seq, bool merge)
    {
        foreach (var a in line.Addons)
        {
            if (!menu.Addons.TryGetValue(a.AddonsId, out var addon)) return $"Addon {a.AddonsId} is not available.";

            if (merge)
            {
                var existing = rows.FirstOrDefault(r => r.ItemId == itemRow.ItemId && r.ItemSl == itemRow.ItemSl && string.Equals(r.AddonsId, addon.AddonsID, StringComparison.OrdinalIgnoreCase));
                if (existing != null) { existing.Qty += a.Qty; continue; }
            }

            rows.Add(new OrderRow
            {
                Seq = ++seq,
                ItemId = itemRow.ItemId,
                ItemSl = itemRow.ItemSl,
                AddonsId = addon.AddonsID,
                ItemName = " + " + addon.AddonsName,
                Rpu = addon.AddonsPrice ?? 0,
                // the addons dialog never sets the happy-hour flag
                IsHappyHourPrice = string.Empty,
                Vat = addon.Vat ?? 0,
                Sd = addon.SD ?? 0,
                ServiceChargePercent = itemRow.ItemId == FrontOfficeRules.OpenItemId ? itemRow.ServiceChargePercent : serviceChargePercent,
                Cpu = 0,
                Qty = a.Qty,
                CategoryId = itemRow.CategoryId,
                Department = itemRow.Department
            });
        }
        return null;
    }
}
