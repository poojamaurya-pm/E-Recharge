using E_Recharge.Models.DTOs;

namespace E_Recharge.Services.IService;

public interface ICustomerService
{
    Task<CustomerResponse> RegisterAsync(CustomerRequest request);
    Task<CustomerResponse> UpdateAsync(int id, CustomerRequest request);
}
