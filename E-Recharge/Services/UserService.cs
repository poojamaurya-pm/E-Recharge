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
    public Task<UserResponse> AddUserAsync(AddUserRequest request)
    {
        if (request is null) throw new BadRequestException("User details are required.");
        return AddUserCoreAsync(request.Name, request.Email, request.Password, request.RoleId);
    }

    /// <summary>Admin-only endpoint: always creates an Agent (RoleId = 2); RoleId is not accepted from the client.</summary>
    public Task<UserResponse> AddAgentAsync(AddAgentRequest request)
    {
        if (request is null) throw new BadRequestException("Agent details are required.");
        return AddUserCoreAsync(request.Name, request.Email, request.Password, AppConstants.AgentRoleId);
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

        // Lower-case role name so it matches [Authorize(Roles = "admin")] / "agent".
        string role = user.Role.Name.ToLowerInvariant();
        (string accessToken, DateTime expiresAt) =
            JwtTokenHelper.GenerateAccessToken(user, role, jwtSettings);

        return LoginResponse.From(user, role, accessToken, expiresAt);
    }

    /// <summary>Shared user creation for AddUser and AddAgent.</summary>
    private async Task<UserResponse> AddUserCoreAsync(string nameInput, string emailInput, string password, int roleId)
    {
        string name = ValidationHelper.CleanText(nameInput);
        string email = ValidationHelper.CleanEmail(emailInput);

        if (name.Length == 0) throw new BadRequestException("Name is required.");
        if (email.Length == 0) throw new BadRequestException("Email is required.");
        ValidationHelper.ValidatePassword(password);

        if (!await users.RoleExistsAsync(roleId))
            throw new BadRequestException(
                $"Role {roleId} does not exist. " +
                $"Use {AppConstants.AdminRoleId} = Admin or {AppConstants.AgentRoleId} = Agent.");
        if (await users.EmailExistsAsync(email))
            throw new ConflictException($"A user with email '{email}' already exists.");

        var user = new User
        {
            Name = name,
            Email = email,
            PasswordHash = PasswordHasher.Hash(password),
            RoleId = roleId,
            IsActive = true,
            CreatedAt = DateTime.Now
        };

        User created = await users.AddAsync(user);
        return UserResponse.From(created);
    }
}
