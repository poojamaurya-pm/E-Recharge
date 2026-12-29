using E_Recharge.Exceptions;
using E_Recharge.Helpers;
using E_Recharge.Models;
using E_Recharge.Models.DTOs;
using E_Recharge.Repositories.IRepository;
using E_Recharge.Services.IService;

namespace E_Recharge.Services;

/// <summary>Business logic for adding Admin / Agent login accounts and logging in.</summary>
public class UserService(IUserRepository users, JwtSettings jwtSettings) : IUserService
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

    public async Task<LoginResponse> LoginAsync(LoginRequest request)
    {
        if (request is null) throw new BadRequestException("Login details are required.");

        string email = ValidationHelper.CleanEmail(request.Email);
        if (email.Length == 0) throw new BadRequestException("Email is required.");
        if (string.IsNullOrWhiteSpace(request.Password))
            throw new BadRequestException("Password is required.");

        // Same error for "email not found" and "wrong password" so we do not reveal which emails exist.
        User? user = await users.GetByEmailAsync(email);
        if (user is null || !PasswordHasher.Verify(request.Password, user.PasswordHash))
            throw new UnauthorizedException("Invalid email or password.");

        if (!user.IsActive)
            throw new UnauthorizedException("User account is inactive.");

        if (user.Role is null)
            throw new InvalidOperationException("User role is not configured.");

        // Lower-case role name so it matches [Authorize(Roles = "agent")] on CustomerController.
        string role = user.Role.Name.ToLowerInvariant();
        (string accessToken, DateTime expiresAt) =
            JwtTokenHelper.GenerateAccessToken(user, role, jwtSettings);

        return LoginResponse.From(user, role, accessToken, expiresAt);
    }
}
