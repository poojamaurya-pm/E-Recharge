using E_Recharge.Models.DTOs;
using E_Recharge.Services.IService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace E_Recharge.Controllers;

/// <summary>
/// Customer endpoints: Controller -> ICustomerService -> ICustomerRepository -> AppDbContext -> SQL Server.
/// Every response uses the standard ApiResponse envelope: { message, error, code, data }.
/// Errors are converted to HTTP status codes by ExceptionHandlingMiddleware.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles ="agent")]
public class CustomerController : ControllerBase
{
    private readonly ICustomerService _customerService;

    public CustomerController(ICustomerService customerService)
    {
        _customerService = customerService;
    }

    /// <summary>Add Customer - POST api/Customer/RegisterCustomer</summary>
    [HttpPost("RegisterCustomer")]
    public async Task<ActionResult<ApiResponse>> Register([FromBody] CustomerRequest request)
    {
        var created = await _customerService.RegisterAsync(request);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse.Success(created, "Customer registered successfully.", StatusCodes.Status201Created));
    }

    /// <summary>Update Customer - PUT api/Customer/UpdateCustomer/5</summary>
    [HttpPut("UpdateCustomer/{id:int}")]
    public async Task<ActionResult<ApiResponse>> Update(int id, [FromBody] CustomerRequest request)
    {
        var updated = await _customerService.UpdateAsync(id, request);
        return Ok(ApiResponse.Success(updated, "Customer updated successfully."));
    }

    /// <summary>Get All Customers - GET api/Customer/GetAllCustomer</summary>
    [HttpGet("GetAllCustomer")]
    public async Task<ActionResult<ApiResponse>> GetAll()
    {
        var list = await _customerService.GetAllAsync();
        return Ok(ApiResponse.Success(list, "Customers fetched successfully."));
    }

    /// <summary>Get Customer By Id - GET api/Customer/GetCustomerById/5</summary>
    [HttpGet("GetCustomerById/{id:int}")]
    public async Task<ActionResult<ApiResponse>> GetById(int id)
    {
        var customer = await _customerService.GetByIdAsync(id);
        return Ok(ApiResponse.Success(customer, "Customer fetched successfully."));
    }

    /// <summary>Get Customers of an Agent - GET api/Customer/GetCustomerAgentBy/2</summary>
    [HttpGet("GetCustomerAgentBy/{agentId:int}")]
    public async Task<ActionResult<ApiResponse>> GetCustomerAgentBy(int agentId)
    {
        var list = await _customerService.GetCustomerAgentByAsync(agentId);
        return Ok(ApiResponse.Success(list, "Agent customers fetched successfully."));
    }
}
