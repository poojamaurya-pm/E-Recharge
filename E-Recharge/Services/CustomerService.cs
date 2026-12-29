using E_Recharge.Exceptions;
using E_Recharge.Helpers;
using E_Recharge.Models;
using E_Recharge.Models.DTOs;
using E_Recharge.Repositories.IRepository;
using E_Recharge.Services.IService;

namespace E_Recharge.Services;

/// <summary>Business logic for adding, updating and reading customers.</summary>
public class CustomerService(ICustomerRepository customers, IUserRepository users) : ICustomerService
{
    public async Task<CustomerResponse> RegisterAsync(CustomerRequest request)
    {
        if (request is null) throw new BadRequestException("Customer details are required.");

        var clean = Normalise(request);
        ValidationHelper.ValidateMobileNumber(clean.MobileNumber);
        await ValidateAgentAsync(request.AgentId);

        if (await customers.MeterNumberExistsAsync(clean.MeterNumber))
            throw new ConflictException($"A customer with meter number '{clean.MeterNumber}' already exists.");

        // Id, IsActive and CreatedAt are always controlled by the server.
        var customer = new Customer
        {
            Name = clean.Name,
            MobileNumber = clean.MobileNumber,
            Address = clean.Address,
            MeterNumber = clean.MeterNumber,
            AgentId = request.AgentId,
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

        var clean = Normalise(request);
        ValidationHelper.ValidateMobileNumber(clean.MobileNumber);
        await ValidateAgentAsync(request.AgentId);

        // Exclude this customer's own row so keeping the same meter number is allowed.
        if (await customers.MeterNumberExistsAsync(clean.MeterNumber, excludeCustomerId: id))
            throw new ConflictException($"A customer with meter number '{clean.MeterNumber}' already exists.");

        existing.Name = clean.Name;
        existing.MobileNumber = clean.MobileNumber;
        existing.Address = clean.Address;
        existing.MeterNumber = clean.MeterNumber;
        existing.AgentId = request.AgentId;
        // Id, CreatedAt and IsActive are preserved from the existing row.

        Customer updated = await customers.UpdateAsync(existing);
        return CustomerResponse.From(updated);
    }

    public async Task<List<CustomerResponse>> GetAllAsync()
    {
        var list = await customers.GetAllAsync();
        return list.Select(CustomerResponse.From).ToList();
    }

    public async Task<CustomerResponse> GetByIdAsync(int id)
    {
        Customer customer = await customers.GetByIdAsync(id)
            ?? throw new NotFoundException($"Customer {id} not found.");
        return CustomerResponse.From(customer);
    }

    public async Task<List<CustomerResponse>> GetCustomerAgentByAsync(int agentId)
    {
        await ValidateAgentAsync(agentId);
        var list = await customers.GetByAgentAsync(agentId);
        return list.Select(CustomerResponse.From).ToList();
    }

    /// <summary>Trims text fields and upper-cases the meter number.</summary>
    private static (string Name, string MobileNumber, string Address, string MeterNumber) Normalise(CustomerRequest request)
        => (
            ValidationHelper.CleanText(request.Name),
            ValidationHelper.CleanText(request.MobileNumber),
            ValidationHelper.CleanText(request.Address),
            ValidationHelper.CleanUpper(request.MeterNumber)
        );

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
