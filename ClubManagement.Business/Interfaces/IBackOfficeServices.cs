using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

/// <summary>User-wise Back Office menus: what a user may open, and User Management's assignment.</summary>
public interface IUserMenuService
{
    /// <summary>
    /// The sidebar: every code menu for admins and the dev super user, otherwise the assigned active menus.
    /// A menu with an empty Route has no web page yet; the sidebar shows it as "coming soon".
    /// </summary>
    Task<List<MyMenuDto>> GetMyMenusAsync(string userId, bool isSuperUser);

    /// <summary>True when the user may open the menu (the API check behind [MenuPermission]).</summary>
    Task<bool> HasMenuAsync(string userId, bool isSuperUser, int menuId);

    Task<List<BackOfficeUserDto>> GetUsersAsync();
    Task<Result<UserMenusResponse>> GetUserMenusAsync(string userId);
    Task<Result> SaveUserMenusAsync(SaveUserMenusRequest request);
}

/// <summary>Company Setup: company information and the menu sync from code to FB_UserMenu.</summary>
public interface ICompanySetupService
{
    Task<CompanyInfoDto> GetCompanyAsync();
    Task<Result> SaveCompanyAsync(CompanyInfoDto company);

    /// <summary>Stores the new logo path (or null to remove it); Data = the previous path, so its file can be deleted.</summary>
    Task<Result<string>> SetLogoAsync(string? imageUrl);

    /// <summary>Compares the code menus with FB_UserMenu without writing anything.</summary>
    Task<Result<MenuSyncResponse>> PreviewMenuSyncAsync();

    /// <summary>Inserts new menus, updates changed ones and deactivates menus no longer in code.</summary>
    Task<Result<MenuSyncResponse>> SyncMenusAsync(string userId);
}

/// <summary>Software Configuration: the settings legacy FrmGlobalSetup shows.</summary>
public interface ISoftwareConfigurationService
{
    Task<SoftwareConfigurationDto> GetAsync();
    Task<Result> SaveAsync(SoftwareConfigurationDto configuration);
}

/// <summary>Counter Management: the counters (CounterList) the desktop matches by MAC address.</summary>
public interface ICounterService
{
    Task<CountersResponse> GetAsync();
    Task<Result<CounterDto>> SaveAsync(SaveCounterRequest request, string userId);
}

/// <summary>Kitchen Management: the kitchens (Department) items and KOTs are routed to.</summary>
public interface IKitchenService
{
    Task<KitchensResponse> GetAsync(string userId, bool isSuperUser);
    Task<Result<KitchenDto>> SaveAsync(SaveKitchenRequest request, string userId);
    Task<Result> DeleteAsync(int id, string userId, bool isSuperUser);
}

/// <summary>VAT Setup: the VAT percent in GlobalSetup.</summary>
public interface IVatSetupService
{
    Task<VatSetupDto> GetAsync();
    Task<Result> SaveAsync(VatSetupDto request);
}

/// <summary>Printer Setup: the printer each area's invoices print on.</summary>
public interface IPrinterSetupService
{
    Task<PrinterSetupResponse> GetAsync();
    Task<Result> SaveAsync(SavePrinterSetupRequest request);
}

/// <summary>Unit Type: the units raw materials and recipes are measured in.</summary>
public interface IUnitTypeService
{
    Task<List<UnitTypeDto>> GetAsync();
    Task<Result<UnitTypeDto>> SaveAsync(SaveUnitTypeRequest request);
    Task<Result> DeleteAsync(int id);
}

/// <summary>Credit Card Management: the cards payments can be taken by.</summary>
public interface ICreditCardService
{
    Task<List<CreditCardDto>> GetAsync();
    Task<Result<CreditCardDto>> SaveAsync(SaveCreditCardRequest request);
}

/// <summary>Bank Management: the banks payments can be taken through.</summary>
public interface IBankService
{
    Task<List<BankDto>> GetAsync();
    Task<Result<BankDto>> SaveAsync(SaveBankRequest request);
}

public interface IWaiterService
{
    Task<WaitersResponse> GetAsync(string userId, bool isSuperUser);
    Task<Result<WaiterDto>> SaveAsync(SaveWaiterRequest request);
    Task<Result> DeleteAsync(string id, string userId, bool isSuperUser);
}

/// <summary>Supplier Type: the kinds suppliers are grouped by.</summary>
public interface ISupplierTypeService
{
    Task<List<SupplierTypeDto>> GetAsync();
    Task<Result<SupplierTypeDto>> SaveAsync(SaveSupplierTypeRequest request, string userId);
    Task<Result> DeleteAsync(int id);
}

/// <summary>Supplier Payment Type: how suppliers are paid.</summary>
public interface ISupplierPaymentTypeService
{
    Task<List<SupplierPaymentTypeDto>> GetAsync();
    Task<Result<SupplierPaymentTypeDto>> SaveAsync(SaveSupplierPaymentTypeRequest request, string userId);
    Task<Result> DeleteAsync(int id);
}

/// <summary>Supplier Management: the suppliers raw materials are bought from.</summary>
public interface ISupplierService
{
    Task<SuppliersResponse> GetAsync();
    Task<Result<SupplierDto>> SaveAsync(SaveSupplierRequest request, string userId);
    Task<Result> DeleteAsync(int id);
}

/// <summary>Member Category: the active categories available to the Member screen.</summary>
public interface IMemberCategoryService
{
    Task<List<MemberCategoryDto>> GetAsync();
    Task<Result<MemberCategoryDto>> SaveAsync(SaveMemberCategoryRequest request, string userId);
    Task<Result> DeleteAsync(int id);
}

public interface IMemberService
{
    Task<MembersResponse> GetMembersAsync();
    Task<Result<MemberDto>> SaveMemberAsync(SaveMemberRequest request, string userId);
    Task<MemberLookupDto?> LookupMemberAsync(string cardOrMembershipNo);
    Task<List<SetupOptionDto>> GetPaymentTypesAsync();
    Task<Result> TopupAsync(MemberTopupRequest request, string userId);
    Task<List<MemberTopupDto>> GetTopupsAsync(string? memberId, string? cardOrMembershipNo, DateTime from, DateTime to);
    Task<Result> UpdateTopupPayTypeAsync(MemberTopupPayTypeRequest request);
    Task<Result> ChangePinAsync(ChangeMemberPinRequest request);
}
