using ClubManagement.Models.CustomerDisplay;

namespace ClubManagement.Business.Interfaces;

/// <summary>Customer Display: legacy frmCustomerDisplayNew.</summary>
public interface ICustomerDisplayService
{
    Task<CustomerDisplayResponse> GetAsync();
}
