using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>FB_UserMenu (menu definitions) and the menus assigned in UsersSM.WebMenuIds.</summary>
public interface IUserMenuRepository
{
    /// <summary>Every FB_UserMenu row, active or not, in Serial order.</summary>
    Task<List<UserMenuRow>> GetMenusAsync();

    /// <summary>Inserts, updates and deactivates in one transaction.</summary>
    Task SyncMenusAsync(IReadOnlyList<MenuDefinition> inserts, IReadOnlyList<MenuDefinition> updates, IReadOnlyList<int> deactivates, string userId);

    /// <summary>isAdminUser and WebMenuIds of a UsersSM user; null when there is no such user.</summary>
    Task<UserMenuAccess?> GetAccessAsync(string userId);

    Task<List<BackOfficeUserRow>> GetUsersAsync();
    Task<BackOfficeUserDto?> GetUserAsync(string userId);

    /// <summary>Writes UsersSM.WebMenuIds only. Returns false when the user does not exist.</summary>
    Task<bool> SaveUserMenuIdsAsync(string userId, string menuIds);
}

/// <summary>CompanyInfo, the single company row (legacy FrmCompanyInformation).</summary>
public interface ICompanyRepository
{
    Task<CompanyInfoDto?> GetAsync();

    /// <summary>Name, address, VAT no and owner info; the logo (ImageUrl) is kept.</summary>
    Task SaveAsync(CompanyInfoDto company);

    /// <summary>Sets the logo path; false when CompanyInfo has no row yet.</summary>
    Task<bool> SetImageUrlAsync(string? imageUrl);
}

/// <summary>SoftwareConfiguration, the single settings row (legacy FrmGlobalSetup).</summary>
public interface ISoftwareConfigurationRepository
{
    Task<SoftwareConfigurationRow?> GetAsync();
    Task SaveAsync(SoftwareConfigurationDto configuration, TimeSpan happyHourStart, TimeSpan happyHourEnd);
}

/// <summary>CounterList and CounterList_log (legacy FrmCounterManagement).</summary>
public interface ICounterRepository
{
    Task<List<CounterDto>> GetAllAsync();
    Task<string> GetNextCounterIdAsync();

    /// <summary>Adds a counter with the next SL and its id; checks the MAC again inside the transaction.</summary>
    Task<(CounterSaveStatus Status, string CounterId)> InsertAsync(string macAddress, int copies, string userName);

    /// <summary>Logs the old row as 'Updated', then updates it; checks the MAC again inside the transaction.</summary>
    Task<CounterSaveStatus> UpdateAsync(string counterId, string macAddress, int copies, string userName);
}

/// <summary>Department, the kitchens (legacy DepartmentManagement).</summary>
public interface IKitchenRepository
{
    Task<List<KitchenDto>> GetAllAsync();
    Task<List<string>> GetPrinterNamesAsync();
    Task<(SetupSaveStatus Status, int Id)> InsertAsync(string name, string printerName, string userName);
    Task<SetupSaveStatus> UpdateAsync(int id, string name, string printerName, string userName);

    /// <summary>The rows that refer to the kitchen, by kind; only kinds with a count above zero.</summary>
    Task<List<UsageCount>> GetUsageAsync(int id);

    /// <summary>False when there is no such kitchen.</summary>
    Task<bool> DeleteAsync(int id);
    Task<string?> GetNameAsync(int id);
}

/// <summary>Per-user rights the legacy Back Office reads from UsersSM.</summary>
public interface IUserPermissionRepository
{
    /// <summary>UsersSM.isDeletePermission = 'Y' (legacy shows Delete buttons only then).</summary>
    Task<bool> HasDeletePermissionAsync(string userId);
}

/// <summary>GlobalSetup.VATPrcnt (legacy FrmVATSetup).</summary>
public interface IVatSetupRepository
{
    /// <summary>The first row's VAT percent; null when there is no row or no value.</summary>
    Task<decimal?> GetAsync();
    Task SaveAsync(decimal vatPercent);
}

/// <summary>Area.PrinterName (legacy PrinterManagement).</summary>
public interface IPrinterSetupRepository
{
    Task<List<AreaPrinterDto>> GetAreasAsync();
    Task<List<string>> GetPrinterNamesAsync();

    /// <summary>Updates every given area in one transaction; false (nothing written) when an area does not exist.</summary>
    Task<bool> SaveAsync(IReadOnlyList<AreaPrinterRequest> areas);
}

/// <summary>UnitType (legacy UnitTypeManagement).</summary>
public interface IUnitTypeRepository
{
    Task<List<UnitTypeDto>> GetAllAsync();
    Task<(SetupSaveStatus Status, int Id)> InsertAsync(string name);
    Task<SetupSaveStatus> UpdateAsync(int id, string name);
    Task<List<UsageCount>> GetUsageAsync(int id);
    Task<string?> GetNameAsync(int id);
    Task<bool> DeleteAsync(int id);
}

/// <summary>CreditCardList (legacy CreditCardManagement); no delete, as legacy.</summary>
public interface ICreditCardRepository
{
    Task<List<CreditCardDto>> GetAllAsync();
    Task<(SetupSaveStatus Status, int Id)> InsertAsync(CreditCardDto card);
    Task<SetupSaveStatus> UpdateAsync(CreditCardDto card);
}

/// <summary>BANKLIST (legacy BankManagement); no delete, as legacy.</summary>
public interface IBankRepository
{
    Task<List<BankDto>> GetAllAsync();
    Task<(SetupSaveStatus Status, int Id)> InsertAsync(BankDto bank);
    Task<SetupSaveStatus> UpdateAsync(BankDto bank);
}

/// <summary>WaiterSetup (legacy CLWaiterSetup). Passwords stay plain text, as the desktop and the web login read them.</summary>
public interface IWaiterRepository
{
    Task<List<WaiterDto>> GetAllAsync();
    Task<(WaiterSaveStatus Status, string Id)> InsertAsync(WaiterDto waiter, string password);

    /// <summary>A null password keeps the stored one.</summary>
    Task<WaiterSaveStatus> UpdateAsync(WaiterDto waiter, string? password);
    Task<string?> GetNameAsync(string id);
    Task<List<UsageCount>> GetUsageAsync(string id);
    Task<bool> DeleteAsync(string id);
}

/// <summary>SupplierType (legacy SupplierTypeManagement).</summary>
public interface ISupplierTypeRepository
{
    Task<List<SupplierTypeDto>> GetAllAsync();
    Task<(SetupSaveStatus Status, int Id)> InsertAsync(string name, string userId);
    Task<SetupSaveStatus> UpdateAsync(int id, string name, string userId);
    Task<string?> GetNameAsync(int id);
    Task<List<UsageCount>> GetUsageAsync(int id);
    Task<bool> DeleteAsync(int id);
}

/// <summary>PaymentTypeManagement (legacy SupplierPaymentTypeManagement).</summary>
public interface ISupplierPaymentTypeRepository
{
    Task<List<SupplierPaymentTypeDto>> GetAllAsync();
    Task<(SetupSaveStatus Status, int Id)> InsertAsync(string name, string userId);
    Task<SetupSaveStatus> UpdateAsync(int id, string name, string userId);
    Task<string?> GetNameAsync(int id);
    Task<List<UsageCount>> GetUsageAsync(int id);
    Task<bool> DeleteAsync(int id);
}

/// <summary>Supplier and its QBVendors row (legacy FrmSupplierEntry).</summary>
public interface ISupplierRepository
{
    Task<List<SupplierDto>> GetAllAsync();
    Task<List<SetupOptionDto>> GetSupplierTypesAsync();
    Task<List<SetupOptionDto>> GetPaymentTypesAsync();

    /// <summary>Id 0 inserts. Text values are already trimmed; empty optional values are saved as empty text, as legacy.</summary>
    Task<(SupplierSaveStatus Status, int Id)> SaveAsync(SupplierDto supplier, DateTime doe, string userId);
    Task<string?> GetNameAsync(int id);
    Task<List<UsageCount>> GetUsageAsync(int id);
    Task<bool> DeleteAsync(int id);
}

/// <summary>dbo.mem_MemberType (legacy member category data).</summary>
public interface IMemberCategoryRepository
{
    Task<List<MemberCategoryDto>> GetAllAsync();
    Task<(SetupSaveStatus Status, int Id)> InsertAsync(MemberCategoryDto category, int userId, string userName);
    Task<SetupSaveStatus> UpdateAsync(MemberCategoryDto category, int userId, string userName);
    Task<string?> GetNameAsync(int id);
    Task<List<UsageCount>> GetUsageAsync(int id);
    Task<bool> DeleteAsync(int id);
}

public interface IMemberRepository
{
    Task<MembersResponse> GetMembersAsync();
    Task<(bool Saved, string Id, string Message)> SaveMemberAsync(SaveMemberRequest request, string userId);
    Task<MemberLookupDto?> LookupMemberAsync(string cardOrMembershipNo);
    Task<List<SetupOptionDto>> GetPaymentTypesAsync();
    Task<(bool Saved, string TopupId, string Message)> TopupAsync(MemberTopupRequest request, string userId);
    Task<List<MemberTopupDto>> GetTopupsAsync(string? memberId, string? cardOrMembershipNo, DateTime from, DateTime to);
    Task<(bool Saved, string Message)> UpdateTopupPayTypeAsync(MemberTopupPayTypeRequest request);
    Task<(bool Saved, string Message)> ChangePinAsync(string cardNo, string currentPinHash, string newPinHash);
}
