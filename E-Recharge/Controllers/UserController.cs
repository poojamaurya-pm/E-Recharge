using E_Recharge.Models.DTOs;
using E_Recharge.Services.IService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace E_Recharge.Controllers;

/// <summary>
/// User endpoints: Controller -> IUserService -> IUserRepository -> AppDbContext -> SQL Server.
/// AddUser and Login are anonymous; AddAgent is Admin only.
/// Every response uses the standard ApiResponse envelope: { message, error, code, data }.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class UserController : ControllerBase
{
    private readonly IUserService _userService;

    public UserController(IUserService userService)
    {
        _userService = userService;
    }

    /// <summary>Add User (Admin or Agent) - POST api/User/AddUser. Kept anonymous for compatibility.</summary>
    [HttpPost("AddUser")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse>> AddUser([FromBody] AddUserRequest request)
    {
        var created = await _userService.AddUserAsync(request);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse.Success(created, "User added successfully.", StatusCodes.Status201Created));
    }

    /// <summary>Add Agent with login credentials - POST api/User/AddAgent (Admin only)</summary>
    [HttpPost("AddAgent")]
    [Authorize(Roles = "admin")]
    public async Task<ActionResult<ApiResponse>> AddAgent([FromBody] AddAgentRequest request)
    {
        var created = await _userService.AddAgentAsync(request);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse.Success(created, "Agent added successfully.", StatusCodes.Status201Created));
    }

    /// <summary>Login and generate a JWT access token - POST api/User/Login</summary>
    [HttpPost("Login")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse>> Login([FromBody] LoginRequest request)
    {
        var login = await _userService.LoginAsync(request);
        return Ok(ApiResponse.Success(login, "Login successful."));
    }
}
