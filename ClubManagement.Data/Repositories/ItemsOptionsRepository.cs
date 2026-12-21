using System.Text;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Legacy frmItemsOptionsSetup: ItemsOptions, one row per option in an item's option group. Its trigger
/// trg_ItemsOptions_Log copies every update and delete to ItemsOptions_Log. Sales keep the group's name
/// (Sale.OptionsGroupName), so a group's name never changes and a name is never given out twice.
/// </summary>
// The live database runs at compatibility level 100: no TRY_CAST, OPENJSON, STRING_SPLIT or IIF here.
public class ItemsOptionsRepository : IItemsOptionsRepository
{
    /// <summary>What names an option group (all text). Tables missing from a database are skipped.</summary>
    private static readonly TableReference[] References =
    {
        new("Sale", "OptionsGroupName", "sale lines", IsText: true),
        new("TempSales", "OptionsGroupName", "open order lines", IsText: true),
        new("TempHoldSales", "OptionsGroupName", "held order lines", IsText: true),
        new("TempSalesPrint", "OptionsGroupName", "unprinted order lines", IsText: true),
    };

    /// <summary>
    /// The next group name for @ItemId: the item id, "OG" and one more than the highest number any group with that
    /// prefix has had, deleted groups (ItemsOptions_Log) included. Legacy took MAX(GroupName) of the item's own
    /// groups as text, so "OG10" sorted below "OG9", and a group of another item with the same prefix was missed.
    /// </summary>
    private const string NextGroupNameSql = @"
DECLARE @Prefix nvarchar(30) = @ItemId + N'OG';
DECLARE @PrefixLen int = LEN(@Prefix);
DECLARE @Used TABLE (GroupName nvarchar(10));
INSERT INTO @Used SELECT GroupName FROM dbo.ItemsOptions WITH (UPDLOCK, HOLDLOCK) WHERE LEFT(GroupName, @PrefixLen) = @Prefix;
IF OBJECT_ID('dbo.ItemsOptions_Log', 'U') IS NOT NULL
    INSERT INTO @Used SELECT GroupName FROM dbo.ItemsOptions_Log WHERE LEFT(GroupName, @PrefixLen) = @Prefix;
DECLARE @NextNo int = 1 + ISNULL((
    SELECT MAX(CAST(SUBSTRING(GroupName, @PrefixLen + 1, 9) AS int)) FROM @Used
    WHERE LEN(GroupName) > @PrefixLen AND LEN(GroupName) <= @PrefixLen + 9
      AND SUBSTRING(GroupName, @PrefixLen + 1, 9) NOT LIKE '%[^0-9]%'), 0);
DECLARE @NextName nvarchar(40) = @Prefix + CAST(@NextNo AS nvarchar(10));";

    private readonly IDbConnectionFactory _connectionFactory;

    public ItemsOptionsRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // CLCategory.BindCombo: every category.
    public async Task<List<ItemCategoryOptionDto>> GetCategoriesAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<ItemCategoryOptionDto>(
            "SELECT LTRIM(RTRIM(Category_Id)) AS Id, ISNULL(Category_Name, '') AS Name FROM dbo.Category ORDER BY Category_Name, Category_Id")).ToList();
    }

    // CLItems.BindCombo(category): every item of the category, active or not.
    public async Task<List<ItemsOptionsItemDto>> GetItemsAsync()
    {
        const string sql = @"
SELECT LTRIM(RTRIM(Item_id)) AS ItemId, ISNULL(Item_name, '') AS Name, LTRIM(RTRIM(ISNULL(Item_CategoryId, ''))) AS CategoryId,
       CAST(CASE WHEN IsActive = 'Y' THEN 1 ELSE 0 END AS bit) AS IsActive,
       CAST(CASE WHEN IsOptionsAvailable = 'Y' THEN 1 ELSE 0 END AS bit) AS IsOptionsAvailable
FROM dbo.Items
WHERE LTRIM(RTRIM(ISNULL(Item_id, ''))) <> ''
ORDER BY Item_name, ID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<ItemsOptionsItemDto>(sql)).ToList();
    }

    // CLOptions.SelectAll: every option with its kitchen, by name.
    public async Task<List<ItemsOptionsOptionDto>> GetOptionsAsync()
    {
        const string sql = @"
SELECT LTRIM(RTRIM(o.OptionsID)) AS Id, ISNULL(o.OptionsName, '') AS Name, ISNULL(d.DepartmentName, '') AS KitchenName
FROM dbo.Options o
LEFT JOIN dbo.Department d ON d.ID = o.KitchenID
ORDER BY o.OptionsName, o.OptionsID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<ItemsOptionsOptionDto>(sql)).ToList();
    }

    // SelectGroupByItemID + SelectAllByItemIDGroup + GetGroupNameByItemID in one read.
    public async Task<ItemOptionGroupsResponse?> GetGroupsAsync(string itemId)
    {
        var sql = @"
IF NOT EXISTS (SELECT 1 FROM dbo.Items WHERE Item_id = @ItemId) BEGIN SELECT CAST(0 AS bit) AS Found; RETURN; END
SELECT CAST(1 AS bit) AS Found;
SELECT GroupName, MinOption, MaxOption, OptionsID FROM (
    SELECT ISNULL(GroupName, '') AS GroupName, ISNULL(MinOption, 0) AS MinOption, ISNULL(MaxOption, 0) AS MaxOption,
           LTRIM(RTRIM(OptionsID)) AS OptionsID, ItemsOptionsID
    FROM dbo.ItemsOptions WHERE Item_id = @ItemId
) g ORDER BY GroupName, ItemsOptionsID;
" + NextGroupNameSql + @"
SELECT @NextName AS NextName;";

        using var db = _connectionFactory.CreateConnection();
        using var grid = await db.QueryMultipleAsync(sql, new { ItemId = itemId });
        if (!await grid.ReadSingleAsync<bool>())
        {
            return null;
        }

        var rows = (await grid.ReadAsync<(string GroupName, int MinOption, int MaxOption, string OptionsID)>()).ToList();
        var next = await grid.ReadSingleAsync<string>();

        return new ItemOptionGroupsResponse
        {
            ItemId = itemId,
            NextGroupName = next.Length <= ItemsOptionsRules.GroupNameMax ? next : string.Empty,
            Groups = rows
                .GroupBy(r => r.GroupName.Trim())
                .Select(g => new ItemOptionGroupDto
                {
                    GroupName = g.Key,
                    // Legacy showed the first row's limits (every live group has one value).
                    MinOption = g.First().MinOption,
                    MaxOption = g.First().MaxOption,
                    OptionIds = g.Select(r => r.OptionsID).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                })
                .ToList(),
        };
    }

    /// <summary>
    /// btnSave_Click in one transaction. Legacy deleted the whole group and inserted it again; here only what changed
    /// is written, so kept rows keep their ItemsOptionsID and the log shows real changes. Category_Id is the item's
    /// category (legacy wrote the category chosen on the form, which is the item's). UpdateDate is the day only, as
    /// legacy wrote it (DateTime.Now.ToShortDateString()).
    /// </summary>
    public async Task<(ItemOptionGroupSaveStatus Status, string GroupName)> SaveAsync(
        string itemId, string? groupName, int minOption, int maxOption, IReadOnlyList<string> optionIds, string userId)
    {
        var parameters = new DynamicParameters();
        parameters.Add("ItemId", itemId);
        parameters.Add("GroupName", groupName ?? string.Empty);
        parameters.Add("Min", minOption);
        parameters.Add("Max", maxOption);
        parameters.Add("UserId", userId);

        var values = new StringBuilder();
        for (var i = 0; i < optionIds.Count; i++)
        {
            values.Append(i == 0 ? "" : ", ").Append($"(@O{i}, {i})");
            parameters.Add($"O{i}", optionIds[i]);
        }

        var sql = @"
SET XACT_ABORT ON;
BEGIN TRAN;
DECLARE @CategoryId nchar(10);
SELECT TOP (1) @CategoryId = Item_CategoryId FROM dbo.Items WITH (HOLDLOCK) WHERE Item_id = @ItemId;
IF @@ROWCOUNT = 0 BEGIN ROLLBACK; SELECT 1 AS Status, N'' AS GroupName; RETURN; END

DECLARE @Lines TABLE (OptionsID nvarchar(4) NOT NULL PRIMARY KEY, Seq int NOT NULL);
INSERT INTO @Lines (OptionsID, Seq) VALUES " + values + @";
IF EXISTS (SELECT 1 FROM @Lines l WHERE NOT EXISTS (SELECT 1 FROM dbo.Options o WITH (HOLDLOCK) WHERE o.OptionsID = l.OptionsID))
BEGIN ROLLBACK; SELECT 3 AS Status, N'' AS GroupName; RETURN; END

DECLARE @Group nvarchar(10);
IF @GroupName <> N''
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.ItemsOptions WITH (UPDLOCK, HOLDLOCK) WHERE Item_id = @ItemId AND GroupName = @GroupName)
    BEGIN ROLLBACK; SELECT 2 AS Status, N'' AS GroupName; RETURN; END
    SET @Group = @GroupName;
END
ELSE
BEGIN
" + NextGroupNameSql + @"
    IF LEN(@NextName) > 10 BEGIN ROLLBACK; SELECT 4 AS Status, @NextName AS GroupName; RETURN; END
    SET @Group = @NextName;
END

DECLARE @Today date = CAST(GETDATE() AS date);

DELETE r FROM dbo.ItemsOptions r
WHERE r.Item_id = @ItemId AND r.GroupName = @Group AND NOT EXISTS (SELECT 1 FROM @Lines l WHERE l.OptionsID = r.OptionsID);

UPDATE r SET MinOption = @Min, MaxOption = @Max, UpdateBy = @UserId, UpdateDate = @Today
FROM dbo.ItemsOptions r
WHERE r.Item_id = @ItemId AND r.GroupName = @Group AND (ISNULL(r.MinOption, -1) <> @Min OR ISNULL(r.MaxOption, -1) <> @Max);

INSERT INTO dbo.ItemsOptions (Category_Id, Item_id, OptionsID, MinOption, MaxOption, GroupName, UpdateBy, UpdateDate)
SELECT @CategoryId, @ItemId, l.OptionsID, @Min, @Max, @Group, @UserId, @Today
FROM @Lines l
WHERE NOT EXISTS (SELECT 1 FROM dbo.ItemsOptions r WHERE r.Item_id = @ItemId AND r.GroupName = @Group AND r.OptionsID = l.OptionsID)
ORDER BY l.Seq;
COMMIT;
SELECT 0 AS Status, @Group AS GroupName;";

        using var db = _connectionFactory.CreateConnection();
        var row = await db.QuerySingleAsync<(int Status, string GroupName)>(sql, parameters);
        return ((ItemOptionGroupSaveStatus)row.Status, row.GroupName ?? string.Empty);
    }

    public async Task<List<UsageCount>> GetUsageAsync(string groupName)
    {
        using var db = _connectionFactory.CreateConnection();
        return await SetupSql.CountReferencesAsync(db, References, groupName);
    }

    // btnDelete_Click: delete from ItemsOptions where GroupName = group (the item's rows only here; names are per item).
    public async Task<bool> DeleteAsync(string itemId, string groupName)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync("DELETE FROM dbo.ItemsOptions WHERE Item_id = @ItemId AND GroupName = @GroupName",
            new { ItemId = itemId, GroupName = groupName }) > 0;
    }
}
