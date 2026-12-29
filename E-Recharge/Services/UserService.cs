using E_Recharge.Exceptions;
using E_Recharge.Helpers;
using E_Recharge.Models;
using E_Recharge.Models.DTOs;
using E_Recharge.Repositories.IRepository;
using E_Recharge.Services.IService;

namespace E_Recharge.Services;

/// <summary>Business logic for adding Admin / Agent login accounts.</summary>
public class UserService(IUserRepository users) : IUserService
{
    public async Task<UserResponse> AddUserAsync(AddUserRequest request)
    {
        if (request is null) throw new BadRequestException("User details are required.");

        string name = ValidationHelper.CleanText(request.Name);
        string email = ValidationHelper.CleanEmail(request.Email);

        if (name.Length == 0) throw new BadRequestException("Name is required.");
        if (email.Length == 0) throw new BadRequestException("Email is required.");
        ValidationHelper.ValidatePassword(request.Password);

        if (!await users.RoleExistsAsync(request.RoleId))
            throw new BadRequestException(
                $"Role {request.RoleId} does not exist. " +
                $"Use {AppConstants.AdminRoleId} = Admin or {AppConstants.AgentRoleId} = Agent.");
        if (await users.EmailExistsAsync(email))
            throw new ConflictException($"A user with email '{email}' already exists.");

        var user = new User
        {
            Name = name,
            Email = email,
            PasswordHash = PasswordHasher.Hash(request.Password),
            RoleId = request.RoleId,
            IsActive = true,
            CreatedAt = DateTime.Now
        };

        User created = await users.AddAsync(user);
        return UserResponse.From(created);
    }
}
