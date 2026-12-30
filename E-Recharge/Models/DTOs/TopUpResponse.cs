using E_Recharge.Helpers;
using E_Recharge.Models;

namespace E_Recharge.Models.DTOs;

/// <summary>Result of an online or cash wallet top-up.</summary>
public class TopUpResponse
{
    public int TransactionId { get; set; }
    public int CustomerId { get; set; }
    public string MeterNumber { get; set; } = string.Empty;
    public string Type { get; set; } = WalletHelper.TypeTopUp;
    public string Source { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string ReferenceNumber { get; set; } = string.Empty;
    public decimal Balance { get; set; }
    public string BalanceStatus { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; }

    public static TopUpResponse From(WalletTransaction transaction, Customer customer, decimal balance) => new()
    {
        TransactionId = transaction.Id,
        CustomerId = customer.Id,
        MeterNumber = customer.MeterNumber,
        Type = transaction.Type,
        Source = transaction.Source,
        Amount = Math.Abs(transaction.Amount),
        ReferenceNumber = transaction.ReferenceNumber,
        Balance = balance,
        BalanceStatus = WalletHelper.GetBalanceStatus(balance),
        Description = transaction.Description,
        CreatedAt = transaction.CreatedAt
    };
}
