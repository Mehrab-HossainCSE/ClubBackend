using ClubManagement.Models.BackOffice;

namespace ClubManagement.Data.Interfaces;

/// <summary>Area (legacy CLArea).</summary>
public interface IAreaRepository
{
    Task<List<AreaSetupDto>> GetAllAsync();
    Task<List<string>> GetPrinterNamesAsync();
    Task<(SetupSaveStatus Status, int Id)> InsertAsync(string name, string printerName);
    Task<SetupSaveStatus> UpdateAsync(int id, string name, string printerName);
    Task<string?> GetNameAsync(int id);
    Task<List<UsageCount>> GetUsageAsync(int id);
    Task<bool> DeleteAsync(int id);
}

/// <summary>TablesSetup and its chairs in ChairSetup (legacy CLTablesSetup + ChairRepository.GenerateChairByTable).</summary>
public interface IDiningTableRepository
{
    Task<List<DiningTableDto>> GetAllAsync();
    Task<List<AreaOption>> GetAreasAsync();

    /// <summary>Adds the table and chairs 1..NoOfChair in one transaction.</summary>
    Task<(DiningTableSaveStatus Status, int Id)> InsertAsync(int areaId, string name, int noOfChair);

    /// <summary>Updates the table; when the chair count changes its chairs are made again (refused while any is booked).</summary>
    Task<DiningTableSaveStatus> UpdateAsync(int id, int areaId, string name, int noOfChair);
    Task<string?> GetNameAsync(int id);
    Task<int> GetBookedChairsAsync(int id);

    /// <summary>Deletes the table and its chairs; false when there is no such table.</summary>
    Task<bool> DeleteAsync(int id);
}

/// <summary>CookInstruction (legacy FrmCookingInstruction).</summary>
public interface ICommentRepository
{
    Task<List<CommentDto>> GetAllAsync();
    Task<(SetupSaveStatus Status, int Id)> InsertAsync(string instruction);
    Task<SetupSaveStatus> UpdateAsync(int id, string instruction);
    Task<string?> GetTextAsync(int id);
    Task<bool> DeleteAsync(int id);
}

/// <summary>ServiceCharge, the service types an order is taken under (legacy ServiceChargeRepositories).</summary>
public interface IServiceChargeRepository
{
    Task<List<ServiceChargeDto>> GetAllAsync();
    Task<(SetupSaveStatus Status, int Id)> InsertAsync(ServiceChargeDto charge, string userName);
    Task<SetupSaveStatus> UpdateAsync(ServiceChargeDto charge);
    Task<string?> GetNameAsync(int id);
    Task<List<UsageCount>> GetUsageAsync(int id);
    Task<bool> DeleteAsync(int id);
}

/// <summary>VoidReason (legacy VoidReasonRepositories).</summary>
public interface IVoidReasonSetupRepository
{
    Task<List<VoidReasonSetupDto>> GetAllAsync();
    Task<(SetupSaveStatus Status, int Id)> InsertAsync(string reason, string userName);
    Task<SetupSaveStatus> UpdateAsync(int id, string reason, string userName);
    Task<string?> GetReasonAsync(int id);
    Task<bool> DeleteAsync(int id);
}

/// <summary>QBAccounts / SorolAccounts, one row each (legacy QBDataRepositories / SorolDataRepositories).</summary>
public interface IAccountsSetupRepository
{
    /// <summary>The single row as column name → value; empty when the table has no row.</summary>
    Task<Dictionary<string, string>> GetAsync(AccountsSystem system);

    /// <summary>Inserts the row when there is none, otherwise updates it (legacy UpdateAccounts).</summary>
    Task SaveAsync(AccountsSystem system, IReadOnlyDictionary<string, string> values);
}
