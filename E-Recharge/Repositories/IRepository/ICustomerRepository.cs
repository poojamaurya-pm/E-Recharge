using E_Recharge.Models;

namespace E_Recharge.Repositories.IRepository;

public interface ICustomerRepository
{
    Task<Customer> AddAsync(Customer customer);
    Task<Customer> UpdateAsync(Customer customer);
    Task<List<Customer>> GetAllAsync();
    Task<Customer?> GetByIdAsync(int id);
    Task<Customer?> GetByLoginAsync(string mobileNumber, string meterNumber);
    Task<List<Customer>> GetByAgentAsync(int agentId);
    Task<bool> MeterNumberExistsAsync(string meterNumber, int? excludeCustomerId = null);
}
