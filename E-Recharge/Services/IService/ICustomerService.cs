using E_Recharge.Models.DTOs;

namespace E_Recharge.Services.IService;

public interface ICustomerService
{
    Task<CustomerResponse> RegisterAsync(CustomerRequest request);
    Task<CustomerResponse> UpdateAsync(int id, CustomerRequest request);
    Task<List<CustomerResponse>> GetAllAsync();
    Task<CustomerResponse> GetByIdAsync(int id);
    Task<List<CustomerResponse>> GetCustomerAgentByAsync(int agentId);
}
