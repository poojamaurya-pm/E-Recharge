using E_Recharge.Models.DTOs;

namespace E_Recharge.Services.IService;

public interface IUserService
{
    Task<UserResponse> AddUserAsync(AddUserRequest request);
    Task<UserResponse> AddAgentAsync(AddAgentRequest request);
    Task<LoginResponse> LoginAsync(LoginRequest request);
}
