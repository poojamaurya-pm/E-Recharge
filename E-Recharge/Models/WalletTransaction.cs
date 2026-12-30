using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace E_Recharge.Models;

/// <summary>
/// Wallet ledger entry. Amount is signed: positive for top-ups, negative for meter charges.
/// Current balance is the sum of a customer's transactions.
/// </summary>
public class WalletTransaction
{
    [Key]
    public int Id { get; set; }

    public int CustomerId { get; set; }

    [ForeignKey(nameof(CustomerId))]
    [JsonIgnore]
    public Customer? Customer { get; set; }

    /// <summary>TopUp or Charge.</summary>
    [Required]
    [StringLength(20)]
    public string Type { get; set; } = string.Empty;

    /// <summary>Online, Cash or MeterReading.</summary>
    [Required]
    [StringLength(20)]
    public string Source { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public decimal? UnitsConsumed { get; set; }

    [Required]
    [StringLength(100)]
    public string ReferenceNumber { get; set; } = string.Empty;

    [StringLength(300)]
    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
