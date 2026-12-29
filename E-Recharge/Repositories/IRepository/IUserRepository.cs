using E_Recharge.Models;

namespace E_Recharge.Repositories.IRepository;

public interface IUserRepository
{
    Task<User> AddAsync(User user);
    Task<User?> GetByIdAsync(int id);
    Task<User?> GetByEmailAsync(string email);
    Task<bool> EmailExistsAsync(string email);
    Task<bool> RoleExistsAsync(int roleId);
}
