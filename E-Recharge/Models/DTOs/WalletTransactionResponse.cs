using E_Recharge.Models;

namespace E_Recharge.Models.DTOs;

/// <summary>One top-up or charge entry in the customer's wallet statement.</summary>
public class WalletTransactionResponse
{
    public int Id { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal? UnitsConsumed { get; set; }
    public string ReferenceNumber { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; }

    public static WalletTransactionResponse From(WalletTransaction transaction) => new()
    {
        Id = transaction.Id,
        Type = transaction.Type,
        Source = transaction.Source,
        Amount = Math.Abs(transaction.Amount),
        UnitsConsumed = transaction.UnitsConsumed,
        ReferenceNumber = transaction.ReferenceNumber,
        Description = transaction.Description,
        CreatedAt = transaction.CreatedAt
    };
}
