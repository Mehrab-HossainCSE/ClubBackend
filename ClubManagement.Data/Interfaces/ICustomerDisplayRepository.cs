using ClubManagement.Models.CustomerDisplay;

namespace ClubManagement.Data.Interfaces;

/// <summary>Customer Display reads (legacy KOTProcessingRepository.SelectAll()).</summary>
public interface ICustomerDisplayRepository
{
    /// <summary>KOTs NEW / PROCESSING / COMPLETE served today, with their member, table, area and sale time.</summary>
    Task<List<CustomerDisplayRow>> GetOpenOrdersAsync(DateTime today);
}
