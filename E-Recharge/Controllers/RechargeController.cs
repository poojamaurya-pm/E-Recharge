using E_Recharge.Exceptions;
using E_Recharge.Helpers;
using E_Recharge.Models;
using E_Recharge.Models.DTOs;
using E_Recharge.Repositories.IRepository;
using E_Recharge.Services.IService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace E_Recharge.Controllers;

/// <summary>
/// Recharge/meter wallet endpoints.
/// POST: Controller -> IRechargeService -> IRechargeRepository.
/// GET: Controller -> IRechargeRepository directly.
/// Every response uses the standard ApiResponse envelope: { message, error, code, data }.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class RechargeController : ControllerBase
{
    private readonly IRechargeService _rechargeService;
    private readonly IRechargeRepository _rechargeRepository;
    private readonly CurrentUserHelper _currentUser;

    public RechargeController(
        IRechargeService rechargeService,
        IRechargeRepository rechargeRepository,
        CurrentUserHelper currentUser)
    {
        _rechargeService = rechargeService;
        _rechargeRepository = rechargeRepository;
        _currentUser = currentUser;
    }

    /// <summary>Online top-up for the logged-in Customer only - POST api/Recharge/OnlineTopUp</summary>
    [HttpPost("OnlineTopUp")]
    [Authorize(Roles = "customer")]
    public async Task<ActionResult<ApiResponse>> OnlineTopUp([FromBody] OnlineTopUpRequest request)
    {
        var result = await _rechargeService.OnlineTopUpAsync(request);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse.Success(result, "Online top-up successful.", StatusCodes.Status201Created));
    }

    /// <summary>Cash top-up by an Agent (own customers) or Admin (any customer) - POST api/Recharge/CashTopUp</summary>
    [HttpPost("CashTopUp")]
    [Authorize(Roles = "agent,admin")]
    public async Task<ActionResult<ApiResponse>> CashTopUp([FromBody] CashTopUpRequest request)
    {
        var result = await _rechargeService.CashTopUpAsync(request);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse.Success(result, "Cash top-up successful.", StatusCodes.Status201Created));
    }

    /// <summary>Record a meter's total kWh reading and charge units used since the last reading - POST api/Recharge/MeterReading</summary>
    [HttpPost("MeterReading")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse>> MeterReading([FromBody] MeterReadingRequest request)
    {
        var result = await _rechargeService.RecordMeterReadingAsync(request);
        string message = result.AmountCharged > 0
            ? "Meter reading recorded and customer charged."
            : "Meter reading recorded.";

        return StatusCode(StatusCodes.Status201Created,
            ApiResponse.Success(result, message, StatusCodes.Status201Created));
    }

    /// <summary>Current balance, low-balance flag and statement for a date range - GET api/Recharge/BalanceAndStatement</summary>
    [HttpGet("BalanceAndStatement")]
    [Authorize(Roles = "admin,agent")]
    public async Task<ActionResult<ApiResponse>> BalanceAndStatement(
        [FromQuery] int customerId,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate)
    {
        if (customerId <= 0)
            throw new BadRequestException("CustomerId must be greater than zero.");
        if (fromDate.HasValue && toDate.HasValue && fromDate.Value.Date > toDate.Value.Date)
            throw new BadRequestException("fromDate cannot be after toDate.");

        Customer customer = await _rechargeRepository.GetCustomerByIdAsync(customerId)
            ?? throw new NotFoundException($"Customer {customerId} not found.");

        if (!_currentUser.IsAdmin() && customer.AgentId != _currentUser.GetLoggedInUserId())
            throw new ForbiddenException("You can only view your own customers.");

        decimal balance = await _rechargeRepository.GetBalanceAsync(customerId);
        DateTime? fromInclusive = fromDate?.Date;
        DateTime? toExclusive = toDate?.Date.AddDays(1);
        var transactions = await _rechargeRepository.GetTransactionsAsync(customerId, fromInclusive, toExclusive);

        var data = BalanceAndStatementResponse.From(
            customer,
            balance,
            transactions,
            fromDate?.Date,
            toDate?.Date);

        return Ok(ApiResponse.Success(data, "Balance and statement fetched successfully."));
    }
}
