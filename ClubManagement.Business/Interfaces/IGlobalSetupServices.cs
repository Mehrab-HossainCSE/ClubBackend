using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

/// <summary>Area Setup: the areas (Main bar, garden...) tables and invoices belong to.</summary>
public interface IAreaService
{
    Task<AreasResponse> GetAsync(string userId, bool isSuperUser);
    Task<Result<AreaSetupDto>> SaveAsync(SaveAreaRequest request);
    Task<Result> DeleteAsync(int id, string userId, bool isSuperUser);
}

/// <summary>Table Setup: the tables of each area and their chairs.</summary>
public interface IDiningTableService
{
    Task<DiningTablesResponse> GetAsync(string userId, bool isSuperUser);
    Task<Result<DiningTableDto>> SaveAsync(SaveDiningTableRequest request);
    Task<Result> DeleteAsync(int id, string userId, bool isSuperUser);
}

/// <summary>Comments Setup: the comments (cooking instructions) a waiter can add to an order line.</summary>
public interface ICommentService
{
    Task<CommentsResponse> GetAsync(string userId, bool isSuperUser);
    Task<Result<CommentDto>> SaveAsync(SaveCommentRequest request);
    Task<Result> DeleteAsync(int id, string userId, bool isSuperUser);
}

/// <summary>Service Charge: the service types (Dine In, Take Away...) and their charge and VAT.</summary>
public interface IServiceChargeService
{
    Task<ServiceChargesResponse> GetAsync(string userId, bool isSuperUser);
    Task<Result<ServiceChargeDto>> SaveAsync(SaveServiceChargeRequest request, string userId);
    Task<Result> DeleteAsync(int id, string userId, bool isSuperUser);
}

/// <summary>Void Reason: the reasons a bill can be voided for.</summary>
public interface IVoidReasonSetupService
{
    Task<VoidReasonsResponse> GetAsync(string userId, bool isSuperUser);
    Task<Result<VoidReasonSetupDto>> SaveAsync(SaveVoidReasonRequest request, string userId);
    Task<Result> DeleteAsync(int id, string userId, bool isSuperUser);
}

/// <summary>QB Accounts Setup: the account codes QuickBooks or SOROL postings use.</summary>
public interface IAccountsSetupService
{
    Task<AccountsSetupResponse> GetAsync(AccountsSystem system);
    Task<Result> SaveAsync(AccountsSetupDto request);
}
