using E_Recharge.Models.DTOs;
using E_Recharge.Services.IService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace E_Recharge.Controllers;

/// <summary>
/// User endpoints: Controller -> IUserService -> IUserRepository -> AppDbContext -> SQL Server.
/// Every response uses the standard ApiResponse envelope: { message, error, code, data }.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
public class UserController : ControllerBase
{
    private readonly IUserService _userService;

    public UserController(IUserService userService)
    {
        _userService = userService;
    }

    /// <summary>Add User (Admin or Agent) - POST api/User/AddUser</summary>
    [HttpPost("AddUser")]
    public async Task<ActionResult<ApiResponse>> AddUser([FromBody] AddUserRequest request)
    {
        var created = await _userService.AddUserAsync(request);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse.Success(created, "User added successfully.", StatusCodes.Status201Created));
    }

    /// <summary>Login and generate a JWT access token - POST api/User/Login</summary>
    [HttpPost("Login")]
    public async Task<ActionResult<ApiResponse>> Login([FromBody] LoginRequest request)
    {
        var login = await _userService.LoginAsync(request);
        return Ok(ApiResponse.Success(login, "Login successful."));
    }
}
