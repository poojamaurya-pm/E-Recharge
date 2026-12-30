using E_Recharge.Exceptions;
using E_Recharge.Helpers;
using E_Recharge.Models;
using E_Recharge.Models.DTOs;
using E_Recharge.Repositories.IRepository;
using E_Recharge.Services.IService;

namespace E_Recharge.Services;

/// <summary>Business logic for wallet top-ups and meter-reading charges (POST only).</summary>
public class RechargeService(
    IRechargeRepository recharges,
    CurrentUserHelper currentUser) : IRechargeService
{
    /// <summary>Online top-up for the logged-in Customer only.</summary>
    public async Task<TopUpResponse> OnlineTopUpAsync(OnlineTopUpRequest request)
    {
        if (request is null) throw new BadRequestException("Top-up details are required.");
        if (request.Amount <= 0) throw new BadRequestException("Amount must be greater than zero.");

        string paymentReference = ValidationHelper.CleanText(request.PaymentReference);
        if (paymentReference.Length == 0)
            throw new BadRequestException("Payment reference is required.");
        if (paymentReference.Length > 100)
            throw new BadRequestException("Payment reference must not exceed 100 characters.");

        int customerId = currentUser.GetLoggedInUserId();
        Customer customer = await recharges.GetCustomerByIdAsync(customerId)
            ?? throw new UnauthorizedException("Customer account was not found.");
        if (!customer.IsActive)
            throw new UnauthorizedException("Customer account is inactive.");

        if (await recharges.TransactionReferenceExistsAsync(paymentReference))
            throw new ConflictException($"Payment reference '{paymentReference}' has already been processed.");

        var transaction = new WalletTransaction
        {
            CustomerId = customer.Id,
            Type = WalletHelper.TypeTopUp,
            Source = WalletHelper.SourceOnline,
            Amount = request.Amount,
            ReferenceNumber = paymentReference,
            Description = "Online payment top-up",
            CreatedAt = DateTime.Now
        };

        await recharges.AddTransactionAsync(transaction);
        decimal balance = await recharges.GetBalanceAsync(customer.Id);
        return TopUpResponse.From(transaction, customer, balance);
    }

    /// <summary>Cash top-up by an Agent (own customers only) or an Admin (any customer).</summary>
    public async Task<TopUpResponse> CashTopUpAsync(CashTopUpRequest request)
    {
        if (request is null) throw new BadRequestException("Top-up details are required.");
        if (request.CustomerId <= 0) throw new BadRequestException("CustomerId must be greater than zero.");
        if (request.Amount <= 0) throw new BadRequestException("Amount must be greater than zero.");

        int userId = currentUser.GetLoggedInUserId();
        bool callerIsAdmin = currentUser.IsAdmin();
        Customer customer = await recharges.GetCustomerByIdAsync(request.CustomerId)
            ?? throw new NotFoundException($"Customer {request.CustomerId} not found.");

        // Agents may top up only their own customers; Admin can top up any customer.
        if (!callerIsAdmin && customer.AgentId != userId)
            throw new ForbiddenException("You can only top up your own customers.");

        var transaction = new WalletTransaction
        {
            CustomerId = customer.Id,
            Type = WalletHelper.TypeTopUp,
            Source = WalletHelper.SourceCash,
            Amount = request.Amount,
            ReferenceNumber = $"CASH-{Guid.NewGuid():N}",
            Description = $"Cash top-up by {(callerIsAdmin ? "admin" : "agent")} {userId}",
            CreatedAt = DateTime.Now
        };

        await recharges.AddTransactionAsync(transaction);
        decimal balance = await recharges.GetBalanceAsync(customer.Id);
        return TopUpResponse.From(transaction, customer, balance);
    }

    /// <summary>
    /// Records the meter's total kWh reading, calculates units used since the last reading and
    /// deducts the tiered charge for the current calendar month from the customer's wallet.
    /// The first reading is stored as a baseline with zero units and no charge.
    /// </summary>
    public async Task<MeterReadingResponse> RecordMeterReadingAsync(MeterReadingRequest request)
    {
        if (request is null) throw new BadRequestException("Meter reading details are required.");

        string meterNumber = ValidationHelper.CleanUpper(request.MeterNumber);
        if (meterNumber.Length == 0)
            throw new BadRequestException("Meter number is required.");
        if (request.Reading < 0)
            throw new BadRequestException("Meter reading cannot be negative.");

        Customer customer = await recharges.GetCustomerByMeterNumberAsync(meterNumber)
            ?? throw new NotFoundException($"Customer with meter number '{meterNumber}' not found.");

        MeterReading? latest = await recharges.GetLatestReadingAsync(customer.Id);
        if (latest is not null && request.Reading < latest.CurrentReading)
        {
            throw new BadRequestException(
                $"Current reading {request.Reading} cannot be less than the previous reading {latest.CurrentReading}.");
        }

        DateTime now = DateTime.Now;
        decimal unitsConsumed = latest is null ? 0m : request.Reading - latest.CurrentReading;

        DateTime monthStart = new(now.Year, now.Month, 1);
        DateTime nextMonthStart = monthStart.AddMonths(1);
        decimal monthlyUnitsBefore = await recharges.GetMonthlyUnitsAsync(customer.Id, monthStart, nextMonthStart);
        decimal chargeAmount = WalletHelper.CalculateCharge(monthlyUnitsBefore, unitsConsumed);

        var reading = new MeterReading
        {
            CustomerId = customer.Id,
            PreviousReading = latest?.CurrentReading,
            CurrentReading = request.Reading,
            UnitsConsumed = unitsConsumed,
            AmountCharged = chargeAmount,
            ReadingDate = now
        };

        WalletTransaction? chargeTransaction = null;
        if (chargeAmount > 0)
        {
            chargeTransaction = new WalletTransaction
            {
                CustomerId = customer.Id,
                Type = WalletHelper.TypeCharge,
                Source = WalletHelper.SourceMeterReading,
                Amount = -chargeAmount,
                UnitsConsumed = unitsConsumed,
                ReferenceNumber = $"MTR-{Guid.NewGuid():N}",
                Description = $"Meter reading charge for {unitsConsumed:0.###} kWh",
                CreatedAt = now
            };
        }

        await recharges.AddReadingAsync(reading, chargeTransaction);
        decimal balance = await recharges.GetBalanceAsync(customer.Id);

        return MeterReadingResponse.From(
            reading,
            customer,
            balance,
            isInitialReading: latest is null,
            monthlyUnits: monthlyUnitsBefore + unitsConsumed);
    }
}
