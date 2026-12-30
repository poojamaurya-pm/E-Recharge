using E_Recharge.Exceptions;
using E_Recharge.Helpers;
using E_Recharge.Models.DTOs;
using E_Recharge.Repositories.IRepository;
using E_Recharge.Services.IService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace E_Recharge.Controllers;

/// <summary>
/// Customer endpoints. POST/PUT: Controller -> ICustomerService -> ICustomerRepository.
/// GET: Controller -> ICustomerRepository directly.
/// Every response uses the standard ApiResponse envelope: { message, error, code, data }.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class CustomerController : ControllerBase
{
    private readonly ICustomerService _customerService;
    private readonly ICustomerRepository _customerRepository;
    private readonly CurrentUserHelper _currentUser;

    public CustomerController(
        ICustomerService customerService,
        ICustomerRepository customerRepository,
        CurrentUserHelper currentUser)
    {
        _customerService = customerService;
        _customerRepository = customerRepository;
        _currentUser = currentUser;
    }

    /// <summary>Customer login - POST api/Customer/Login (Anonymous; mobile number + meter number)</summary>
    [HttpPost("Login")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse>> Login([FromBody] CustomerLoginRequest request)
    {
        var login = await _customerService.LoginAsync(request);
        return Ok(ApiResponse.Success(login, "Customer login successful."));
    }

    /// <summary>Add Customer - POST api/Customer/RegisterCustomer (Admin assigns AgentId; Agent id comes from token)</summary>
    [HttpPost("RegisterCustomer")]
    [Authorize(Roles = "admin,agent")]
    public async Task<ActionResult<ApiResponse>> Register([FromBody] CustomerRequest request)
    {
        var created = await _customerService.RegisterAsync(request);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse.Success(created, "Customer registered successfully.", StatusCodes.Status201Created));
    }

    /// <summary>Update Customer - PUT api/Customer/UpdateCustomer/5 (Admin any; Agent own only)</summary>
    [HttpPut("UpdateCustomer/{id:int}")]
    [Authorize(Roles = "admin,agent")]
    public async Task<ActionResult<ApiResponse>> Update(int id, [FromBody] CustomerRequest request)
    {
        var updated = await _customerService.UpdateAsync(id, request);
        return Ok(ApiResponse.Success(updated, "Customer updated successfully."));
    }

    /// <summary>Get All Customers - GET api/Customer/GetAllCustomer (Admin only)</summary>
    [HttpGet("GetAllCustomer")]
    [Authorize(Roles = "admin")]
    public async Task<ActionResult<ApiResponse>> GetAll()
    {
        var customers = await _customerRepository.GetAllAsync();
        var data = customers.Select(CustomerResponse.From).ToList();
        return Ok(ApiResponse.Success(data, "Customers fetched successfully."));
    }

    /// <summary>Get Customer By Id - GET api/Customer/GetCustomerById/5 (Admin any; Agent own only)</summary>
    [HttpGet("GetCustomerById/{id:int}")]
    [Authorize(Roles = "admin,agent")]
    public async Task<ActionResult<ApiResponse>> GetById(int id)
    {
        var customer = await _customerRepository.GetByIdAsync(id)
            ?? throw new NotFoundException($"Customer {id} not found.");

        if (!_currentUser.IsAdmin() && customer.AgentId != _currentUser.GetLoggedInUserId())
            throw new ForbiddenException("You can only view your own customers.");

        return Ok(ApiResponse.Success(CustomerResponse.From(customer), "Customer fetched successfully."));
    }

    /// <summary>Get the logged-in Agent's customers from the agent id in their token - GET api/Customer/GetCustomerAgentBy (Agent only)</summary>
    [HttpGet("GetCustomerAgentBy")]
    [Authorize(Roles = "agent")]
    public async Task<ActionResult<ApiResponse>> GetCustomerAgentBy()
    {
        // Agent id comes from the "sub" claim of the JWT, not from the URL/body,
        // so an agent can only fetch their own customers.
        int agentId = _currentUser.GetLoggedInUserId();
        var customers = await _customerRepository.GetByAgentAsync(agentId);
        var data = customers.Select(CustomerResponse.From).ToList();
        return Ok(ApiResponse.Success(data, "Agent customers fetched successfully."));
    }
}
