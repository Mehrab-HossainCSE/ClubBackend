using System.Data;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.FrontOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>
/// Front Office lookups. Every query is the legacy ShopMenuApi / WinForms query, parameterized.
/// The source of each one is noted so the behaviour can be checked against the desktop.
/// </summary>
public class FrontOfficeRepository : IFrontOfficeRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public FrontOfficeRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // ---------- Waiters ----------

    // CLWaiterSetup.FindByName
    public async Task<WaiterRow?> FindWaiterByLoginAsync(string logInName)
    {
        const string sql = @"
SELECT TOP 1 WaiterID, WaiterName, IsActive, IsVoidPermission, IsReprintPermission
FROM   dbo.WaiterSetup
WHERE  WaiterName = @Name OR LogInName = @Name
ORDER  BY CASE WHEN LogInName = @Name THEN 0 ELSE 1 END";
        using var db = _connectionFactory.CreateConnection();
        return await db.QueryFirstOrDefaultAsync<WaiterRow>(sql, new { Name = logInName });
    }

    // WaiterRepositories.IsWaiterValid (+ FrmVoidUserPermission.GetUserRight)
    public async Task<WaiterRow?> FindActiveWaiterAsync(string logInName, string password)
    {
        const string sql = @"
SELECT TOP 1 WaiterID, WaiterName, IsActive, IsVoidPermission, IsReprintPermission
FROM   WaiterSetup
WHERE  LogInName = @LogInName AND [Password] = @Password AND IsActive = 'Y'";
        using var db = _connectionFactory.CreateConnection();
        return await db.QueryFirstOrDefaultAsync<WaiterRow>(sql, new { LogInName = logInName, Password = password });
    }

    // CLWaiterSetup.Find
    public async Task<WaiterRow?> FindWaiterByIdAsync(string waiterId)
    {
        const string sql = "SELECT TOP 1 WaiterID, WaiterName, IsActive, IsVoidPermission, IsReprintPermission FROM WaiterSetup WHERE WaiterID = @WaiterId";
        using var db = _connectionFactory.CreateConnection();
        return await db.QueryFirstOrDefaultAsync<WaiterRow>(sql, new { WaiterId = waiterId });
    }

    // WaiterRepositories.FindWaiter (the waiter recorded on the sale)
    public async Task<WaiterRow?> FindActiveWaiterByLoginAsync(string logInName)
    {
        const string sql = "SELECT TOP 1 WaiterID, WaiterName, IsActive, IsVoidPermission, IsReprintPermission FROM WaiterSetup WHERE LogInName = @LogInName AND IsActive = 'Y'";
        using var db = _connectionFactory.CreateConnection();
        return await db.QueryFirstOrDefaultAsync<WaiterRow>(sql, new { LogInName = logInName });
    }

    // ---------- Areas, tables, chairs ----------

    // AreaRepositories.SelectAll
    public async Task<List<AreaDto>> GetAreasAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<AreaDto>("SELECT AreaId, Name AS AreaName FROM Area ORDER BY AreaId")).ToList();
    }

    // ServiceChargeRepositories.SelectAll
    public async Task<List<ServiceTypeDto>> GetServiceTypesAsync()
    {
        const string sql = "SELECT ID AS Id, ISNULL(ServiceName, '') AS ServiceName, ISNULL(ServiceChargePercent, 0) AS ServiceChargePercent FROM ServiceCharge ORDER BY ID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<ServiceTypeDto>(sql)).ToList();
    }

    // TableRepositories.SelectByAreaWithChair
    public async Task<List<TableRow>> GetTablesAsync(decimal areaId)
    {
        const string sql = @"
SELECT t.TableID, t.TableAreaID, t.TableName, t.NoOfChair, c.Booked,
       ISNULL(t.NoOfChair - ISNULL(c.Booked, 0), 0) AS Free
FROM   dbo.TablesSetup t
LEFT JOIN (SELECT DISTINCT TableId, COUNT(ChairId) Booked FROM dbo.ChairBookingDetails GROUP BY TableId) c ON c.TableId = t.TableID
WHERE  t.TableAreaID = @AreaId
ORDER  BY t.TableID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<TableRow>(sql, new { AreaId = areaId })).ToList();
    }

    // ChairRepository.SelectAllByTableId (one row per chair; booked if any booking row says so)
    public async Task<List<ChairRow>> GetChairsAsync(decimal tableId)
    {
        const string sql = @"
SELECT c.ChairId, t.TableID AS TableId, c.ChairName,
       CAST(MAX(CAST(ISNULL(b.isBooked, 0) AS int)) AS bit) AS IsBooked
FROM   ChairSetup c
INNER JOIN dbo.TablesSetup t ON c.TableId = t.TableID
LEFT JOIN ChairBookingDetails b ON b.ChairId = c.ChairId
WHERE  c.TableId = @TableId
GROUP  BY c.ChairId, t.TableID, c.ChairName
ORDER  BY c.ChairId";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<ChairRow>(sql, new { TableId = tableId })).ToList();
    }

    // ChairBookingDetailsRepository.ReleaseChair
    public async Task<bool> ReleaseChairAsync(decimal chairId)
    {
        const string sql = @"
INSERT INTO ChairBookingHistory (AreaId, TableId, ChairId, MemberId, BookingTime, BookingStartTime, BookingEndTime)
SELECT AreaId, TableId, ChairId, MemberId, BookingTime, BookingStartTime, GETDATE() FROM ChairBookingDetails WHERE ChairId = @ChairId;
DELETE FROM ChairBookingDetails WHERE ChairId = @ChairId;";
        using var db = _connectionFactory.CreateConnection();
        db.Open();
        using var tx = db.BeginTransaction();
        var affected = await db.ExecuteAsync(sql, new { ChairId = chairId }, tx);
        tx.Commit();
        return affected > 0;
    }

    // ChairBookingDetailsRepository.Saves (end time = start + 1 hour, isBooked = 1)
    public async Task BookChairsAsync(decimal areaId, decimal tableId, IEnumerable<decimal> chairIds, string memberCardNo, DateTime now)
    {
        const string sql = @"
INSERT INTO ChairBookingDetails (AreaId, TableId, ChairId, MemberId, BookingTime, BookingStartTime, BookingEndTime, isBooked)
VALUES (@AreaId, @TableId, @ChairId, @MemberId, @Now, @Now, @End, 1)";
        var rows = chairIds.Select(id => new { AreaId = areaId, TableId = tableId, ChairId = id, MemberId = memberCardNo, Now = now, End = now.AddHours(1) });
        using var db = _connectionFactory.CreateConnection();
        db.Open();
        using var tx = db.BeginTransaction();
        await db.ExecuteAsync(sql, rows, tx);
        tx.Commit();
    }

    // ---------- Members ----------

    // CustomerRepositories.SelectMemberByCardNo. The photo join is the legacy one: only the single newest
    // mem_Files row is considered (defect D9, reproduced as agreed).
    public async Task<List<MemberRow>> FindMembersAsync(string card, DateTime today)
    {
        const string sql = @"
SELECT c.PrvCusID, c.CusCategory, c.CusName, c.CardNo, c.MembershipNo, c.PinNo, c.CreditLimit,
       CAST(CASE WHEN DATALENGTH(m.MemImage) > 0 THEN 1 ELSE 0 END AS bit) AS HasPhoto
FROM   Customer c
LEFT JOIN (SELECT TOP 1 MemberId, MemImage FROM dbo.mem_Files ORDER BY CreatedOn DESC) m ON m.MemberId = c.PrvCusID
WHERE  ((c.CardNo = @Card) OR (c.MembershipNo = @Card) AND ISNULL(c.MembershipNo, '') <> '')
  AND  c.Active = 'Yes'
  AND  (@Today < ISNULL(c.ExpireDate, @Tomorrow))";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<MemberRow>(sql, new { Card = card, Today = today.Date, Tomorrow = today.Date.AddDays(1) })).ToList();
    }

    // CustomerRepositories.SelectByMemberID(id, "YES")
    public async Task<MemberRow?> GetActiveMemberAsync(string prvCusId)
    {
        const string sql = @"
SELECT TOP 1 PrvCusID, CusCategory, CusName, CardNo, MembershipNo, PinNo, ISNULL(CreditLimit, 0) AS CreditLimit
FROM   Customer WHERE PrvCusID = @PrvCusID AND Active = 'YES'";
        using var db = _connectionFactory.CreateConnection();
        return await db.QueryFirstOrDefaultAsync<MemberRow>(sql, new { PrvCusID = prvCusId });
    }

    // CustomerRepositories.GetCustomerBalance
    public async Task<decimal> GetBalanceAsync(string prvCusId)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<decimal?>("SP_CustomerCurrentBalance", new { PrvCustId = prvCusId }, commandType: CommandType.StoredProcedure) ?? 0m;
    }

    // SaleRepositories.GetCustomerTodaysSale
    public async Task<decimal> GetTodaysSaleAsync(string prvCusId)
    {
        const string sql = "SELECT SUM(NetAmt) FROM SSummary WHERE PrvCusID = @PrvCusID AND CONVERT(DATE, SaleDT, 101) = CONVERT(DATE, GETDATE(), 101)";
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<decimal?>(sql, new { PrvCusID = prvCusId }) ?? 0m;
    }

    public async Task<byte[]?> GetMemberPhotoAsync(string prvCusId)
    {
        const string sql = @"
SELECT m.MemImage FROM Customer c
INNER JOIN (SELECT TOP 1 MemberId, MemImage FROM dbo.mem_Files ORDER BY CreatedOn DESC) m ON m.MemberId = c.PrvCusID
WHERE c.PrvCusID = @PrvCusID";
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<byte[]?>(sql, new { PrvCusID = prvCusId });
    }

    // frmPasswordVerification.btnSubmit_Click
    public async Task<bool> IsPinValidAsync(string cardNo, string pinHash)
    {
        const string sql = "SELECT COUNT(1) FROM [Customer] WHERE CardNo = @CardNo AND PinNo = @Pin";
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<int>(sql, new { CardNo = cardNo, Pin = pinHash }) > 0;
    }

    // ---------- Menu ----------

    // CategoryRepositories.SelectAll
    public async Task<List<MenuCategory>> GetCategoriesAsync()
    {
        const string sql = @"
SELECT RTRIM(LTRIM(Category_Id)) AS CategoryId, Category_Name AS CategoryName,
       CAST(CASE WHEN DATALENGTH(Category_Image) > 0 THEN 1 ELSE 0 END AS bit) AS HasImage
FROM   dbo.Category ORDER BY Category_Name";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<MenuCategory>(sql)).ToList();
    }

    // ItemRepositories.SelectAllByCategoryID, for all categories at once (active items, ordered by name)
    public async Task<List<ItemRow>> GetActiveItemsAsync()
    {
        const string sql = @"
SELECT RTRIM(LTRIM(Item_CategoryId)) AS Item_CategoryId, Item_id, Item_name, Item_RegularPrice, Item_HHPrice, CPU, Department,
       IsOptionsAvailable, IsInventory, IsOptionsPrice, HHApplicable, IsActive, VatPercent, SDPercent, isPreProductionItem,
       CAST(CASE WHEN DATALENGTH(Item_Image) > 0 THEN 1 ELSE 0 END AS bit) AS HasImage
FROM   Items WHERE IsActive = 'Y' ORDER BY Item_name";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<ItemRow>(sql)).ToList();
    }

    // ItemsOptionsRepositories.SelectGroupByItemID
    public async Task<List<OptionGroupRow>> GetOptionGroupsAsync()
    {
        const string sql = @"
SELECT DISTINCT Item_id, ISNULL(GroupName, '') AS GroupName, ISNULL(MinOption, 0) AS MinOption, ISNULL(MaxOption, 0) AS MaxOption
FROM   dbo.ItemsOptions ORDER BY Item_id, GroupName";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<OptionGroupRow>(sql)).ToList();
    }

    // ItemsOptionsRepositories.SelectAllByItemID (ordered by option name)
    public async Task<List<ItemOptionRow>> GetItemOptionsAsync()
    {
        const string sql = @"
SELECT i.Item_id, ISNULL(i.GroupName, '') AS GroupName, i.OptionsID
FROM   ItemsOptions i INNER JOIN dbo.Options o ON o.OptionsID = i.OptionsID
ORDER  BY i.Item_id, o.OptionsName";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<ItemOptionRow>(sql)).ToList();
    }

    // OptionsRepositories.Find, for every option used by an item
    public async Task<List<OptionRow>> GetOptionsAsync()
    {
        const string sql = @"
SELECT OptionsID, OptionsName, RegularPrice, HHPrice, KitchenID, IsInventory, Vat, SD
FROM   Options WHERE OptionsID IN (SELECT OptionsID FROM ItemsOptions)";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<OptionRow>(sql)).ToList();
    }

    // AddonsRepositories.SelectAll
    public async Task<List<AddonRow>> GetAddonsAsync()
    {
        const string sql = "SELECT AddonsID, AddonsName, AddonsPrice, IsInventory, Vat, SD FROM AddonsSetup ORDER BY AddonsName";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<AddonRow>(sql)).ToList();
    }

    // FrmCokingInsUI.CreateCookingInstruction
    public async Task<List<CookInstructionDto>> GetInstructionsAsync()
    {
        const string sql = "SELECT DISTINCT ID AS Id, ISNULL(Instruction, '') AS Instruction FROM CookInstruction ORDER BY ID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<CookInstructionDto>(sql)).ToList();
    }

    // CLDepartment.SelectAll (open item kitchen list)
    public async Task<List<KitchenDto>> GetKitchensAsync()
    {
        const string sql = "SELECT ID AS Id, ISNULL(DepartmentName, '') AS Name FROM Department ORDER BY ID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<KitchenDto>(sql)).ToList();
    }

    public async Task<SoftwareConfigRow?> GetSoftwareConfigAsync()
    {
        const string sql = "SELECT TOP 1 IsHHEnable, HH_Start, HH_End, IsRawMaterialExpire FROM SoftwareConfiguration";
        using var db = _connectionFactory.CreateConnection();
        return await db.QueryFirstOrDefaultAsync<SoftwareConfigRow>(sql);
    }

    // GlobalRepositories.SelectAll
    public async Task<decimal> GetGlobalServiceChargePercentAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<decimal?>("SELECT TOP 1 ServiceCharge FROM GlobalSetup") ?? 0m;
    }

    public async Task<byte[]?> GetItemImageAsync(string itemId)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<byte[]?>("SELECT TOP 1 Item_Image FROM Items WHERE Item_id = @Id", new { Id = itemId });
    }

    public async Task<byte[]?> GetCategoryImageAsync(string categoryId)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<byte[]?>("SELECT TOP 1 Category_Image FROM Category WHERE Category_Id = @Id", new { Id = categoryId });
    }

    // ---------- Day close, attendance ----------

    // DayCloseRepositroy.IsSalePossible
    public async Task<bool> DayCloseExistsAsync(DateTime date)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<int>("SELECT COUNT(1) FROM dbo.DayClose WHERE DayCloseDate = @Date", new { Date = date.Date }) > 0;
    }

    // Atten_BarcodeTableRepositories.Find
    public async Task<bool> HasAttendanceAsync(string cardNo, DateTime date)
    {
        const string sql = "SELECT COUNT(1) FROM Atten_BarcodeTable WHERE Barcode = @Barcode AND CAST(PDate AS date) = @Date";
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<int>(sql, new { Barcode = cardNo, Date = date.Date }) > 0;
    }

    // Atten_BarcodeTableRepositories.Save, with the values SalesNewMenuUI.SubmitMemberRequest sets
    // (the legacy FIK insert writes every model property, so the int columns get 0).
    public async Task InsertAttendanceAsync(string cardNo, DateTime now)
    {
        const string sql = @"
INSERT INTO Atten_BarcodeTable (Barcode, PTime, PDate, TSec, ShopID, InOutMode, DID, CompanyId, DesignationId, JTID)
VALUES (@Barcode, @PTime, @PDate, @TSec, NULL, NULL, 0, 0, 0, 0)";
        var tsec = Math.Round((decimal)now.TimeOfDay.TotalSeconds, 0, MidpointRounding.AwayFromZero);
        using var db = _connectionFactory.CreateConnection();
        await db.ExecuteAsync(sql, new { Barcode = cardNo, PTime = now.ToString("HH:mm:ss"), PDate = now, TSec = (double)tsec });
    }

    // ---------- Void, reprint ----------

    // SaleRepositories.SelectForVoid
    public async Task<List<SaleLineRow>> GetSaleLinesForVoidAsync(string invoice)
    {
        const string sql = @"
SELECT s.Invoice, s.SaleDT, s.Item_id, s.ItemSL, s.OptionsID, s.AddonsID, s.ItemName, s.RPU, s.SQty, s.rQty,
       s.ServiceCharge, s.ScAmt, s.CounterID, s.PrvCusID, s.UserId, ss.isMemberPaid
FROM   dbo.Sale s
INNER JOIN (SELECT Invoice, isMemberPaid FROM dbo.SSummary) ss ON ss.Invoice = s.Invoice
WHERE  s.Invoice = @Invoice
ORDER  BY s.SalesID";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<SaleLineRow>(sql, new { Invoice = invoice })).ToList();
    }

    // VoidReasonRepositories.SelectAll
    public async Task<List<VoidReasonDto>> GetVoidReasonsAsync()
    {
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<VoidReasonDto>("SELECT Id, ISNULL(Reason, '') AS Reason FROM VoidReason ORDER BY Id")).ToList();
    }

    // FrmVoidInvoice.PrintInvoice: "Invoice not void yet" check
    public async Task<bool> IsVoidedAsync(string invoice)
    {
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteScalarAsync<int>("SELECT COUNT(1) FROM dbo.SSummary WHERE cInvoice = @Invoice", new { Invoice = invoice }) > 0;
    }

    public async Task MarkVoidInvoiceForPrintAsync(string invoice)
    {
        using var db = _connectionFactory.CreateConnection();
        await db.ExecuteAsync("UPDATE Sale SET IsInvoicePrint = 'N' WHERE Invoice = @Invoice", new { Invoice = invoice });
    }

    // SaleRepositories.SelectInvoiceForReprint
    public async Task<List<ReprintSearchItem>> SearchInvoicesForReprintAsync(DateTime from, DateTime to, string card)
    {
        const string sql = @"
SELECT Invoice, CONCAT(Invoice, ' (', c.MembershipNo, ' - ', Area, ')') AS Label
FROM   dbo.SSummary
INNER JOIN dbo.Customer c ON c.PrvCusID = dbo.SSummary.PrvCusID
WHERE  LEFT(Invoice, 2) <> 'cr'
  AND  CAST(CONVERT(NVARCHAR, SaleDT, 101) AS DATETIME) BETWEEN @From AND @To
  AND  ((c.CardNo = @Card OR @Card = '') OR (c.MembershipNo = @Card OR @Card = ''))
ORDER  BY Invoice DESC";
        using var db = _connectionFactory.CreateConnection();
        return (await db.QueryAsync<ReprintSearchItem>(sql, new { From = from.Date, To = to.Date, Card = card })).ToList();
    }

    // ReprintInvoice.PrintInvoice
    public async Task<int> QueueReprintAsync(string invoice, ReprintType type)
    {
        var sql = type switch
        {
            ReprintType.Invoice => "UPDATE dbo.Sale SET IsInvoicePrint = 'N', Reprint = 'Reprint' WHERE Invoice = @Invoice",
            ReprintType.Kot => "UPDATE dbo.Sale SET IsPrinted = 'N', Reprint = 'Reprint' WHERE Invoice = @Invoice",
            _ => "UPDATE dbo.Sale SET IsInvoicePrint = 'N', IsPrinted = 'N', Reprint = 'Reprint' WHERE Invoice = @Invoice"
        };
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync(sql, new { Invoice = invoice });
    }
}
