using E_Recharge.Exceptions;
using E_Recharge.Helpers;
using E_Recharge.Models;
using E_Recharge.Models.DTOs;
using E_Recharge.Repositories.IRepository;
using E_Recharge.Services.IService;

namespace E_Recharge.Services;

/// <summary>Business logic for adding and updating customers (POST / PUT).</summary>
public class CustomerService(
    ICustomerRepository customers,
    IUserRepository users,
    CurrentUserHelper currentUser,
    JwtSettings jwtSettings) : ICustomerService
{
    /// <summary>Customer login with existing mobile number and meter number; returns a customer JWT.</summary>
    public async Task<CustomerLoginResponse> LoginAsync(CustomerLoginRequest request)
    {
        if (request is null) throw new BadRequestException("Login details are required.");

        string mobileNumber = ValidationHelper.CleanText(request.MobileNumber);
        string meterNumber = ValidationHelper.CleanUpper(request.MeterNumber);
        if (mobileNumber.Length == 0) throw new BadRequestException("Mobile number is required.");
        if (meterNumber.Length == 0) throw new BadRequestException("Meter number is required.");

        Customer? customer = await customers.GetByLoginAsync(mobileNumber, meterNumber);
        if (customer is null)
            throw new UnauthorizedException("Invalid mobile number or meter number.");

        if (!customer.IsActive)
            throw new UnauthorizedException("Customer account is inactive.");

        (string accessToken, DateTime expiresAt) =
            JwtTokenHelper.GenerateCustomerAccessToken(customer, jwtSettings);

        return CustomerLoginResponse.From(customer, accessToken, expiresAt);
    }

    public async Task<CustomerResponse> RegisterAsync(CustomerRequest request)
    {
        if (request is null) throw new BadRequestException("Customer details are required.");

        var clean = Normalise(request);
        ValidationHelper.ValidateMobileNumber(clean.MobileNumber);

        int loggedInUserId = currentUser.GetLoggedInUserId();
        bool callerIsAdmin = currentUser.IsAdmin();
        int agentId = await ResolveAgentIdAsync(request.AgentId, loggedInUserId, callerIsAdmin);

        if (await customers.MeterNumberExistsAsync(clean.MeterNumber))
            throw new ConflictException($"A customer with meter number '{clean.MeterNumber}' already exists.");

        // Id, IsActive and CreatedAt are always controlled by the server.
        var customer = new Customer
        {
            Name = clean.Name,
            MobileNumber = clean.MobileNumber,
            Address = clean.Address,
            MeterNumber = clean.MeterNumber,
            AgentId = agentId,
            IsActive = true,
            CreatedAt = DateTime.Now
        };

        Customer created = await customers.AddAsync(customer);
        return CustomerResponse.From(created);
    }

    public async Task<CustomerResponse> UpdateAsync(int id, CustomerRequest request)
    {
        if (request is null) throw new BadRequestException("Customer details are required.");

        Customer existing = await customers.GetByIdAsync(id)
            ?? throw new NotFoundException($"Customer {id} not found.");

        int loggedInUserId = currentUser.GetLoggedInUserId();
        bool callerIsAdmin = currentUser.IsAdmin();

        // Agents may only manage customers registered under their own account.
        if (!callerIsAdmin && existing.AgentId != loggedInUserId)
            throw new ForbiddenException("You can only manage your own customers.");

        var clean = Normalise(request);
        ValidationHelper.ValidateMobileNumber(clean.MobileNumber);
        int agentId = await ResolveAgentIdAsync(request.AgentId, loggedInUserId, callerIsAdmin);

        // Exclude this customer's own row so keeping the same meter number is allowed.
        if (await customers.MeterNumberExistsAsync(clean.MeterNumber, excludeCustomerId: id))
            throw new ConflictException($"A customer with meter number '{clean.MeterNumber}' already exists.");

        existing.Name = clean.Name;
        existing.MobileNumber = clean.MobileNumber;
        existing.Address = clean.Address;
        existing.MeterNumber = clean.MeterNumber;
        existing.AgentId = agentId;
        // Id, CreatedAt and IsActive are preserved from the existing row.

        Customer updated = await customers.UpdateAsync(existing);
        return CustomerResponse.From(updated);
    }

    /// <summary>Trims text fields and upper-cases the meter number.</summary>
    private static (string Name, string MobileNumber, string Address, string MeterNumber) Normalise(CustomerRequest request)
        => (
            ValidationHelper.CleanText(request.Name),
            ValidationHelper.CleanText(request.MobileNumber),
            ValidationHelper.CleanText(request.Address),
            ValidationHelper.CleanUpper(request.MeterNumber)
        );

    /// <summary>
    /// Decides which Agent owns the customer.
    /// Admin: AgentId must be supplied in the request (assign to that Agent).
    /// Agent: AgentId is always the logged-in user's id from the JWT; any AgentId in the body is ignored.
    /// </summary>
    private async Task<int> ResolveAgentIdAsync(int? requestedAgentId, int loggedInUserId, bool callerIsAdmin)
    {
        int agentId;
        if (callerIsAdmin)
        {
            if (!requestedAgentId.HasValue || requestedAgentId.Value <= 0)
                throw new BadRequestException("AgentId is required when an Admin registers or updates a customer.");
            agentId = requestedAgentId.Value;
        }
        else
        {
            agentId = loggedInUserId;
        }

        await ValidateAgentAsync(agentId);
        return agentId;
    }

    /// <summary>Customer.AgentId must point to an existing, active Agent.</summary>
    private async Task ValidateAgentAsync(int agentId)
    {
        User agent = await users.GetByIdAsync(agentId)
            ?? throw new NotFoundException($"Agent {agentId} not found.");

        if (agent.RoleId != AppConstants.AgentRoleId)
            throw new BadRequestException($"User {agentId} is not an Agent.");
        if (!agent.IsActive)
            throw new BadRequestException($"Agent {agentId} is inactive.");
    }
}
