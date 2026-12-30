using System.ComponentModel.DataAnnotations;

namespace E_Recharge.Models.DTOs;

/// <summary>Request for an Agent to top up a customer's wallet with cash.</summary>
public class CashTopUpRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "CustomerId must be greater than zero.")]
    public int CustomerId { get; set; }

    [Range(typeof(decimal), "0.01", "79228162514264337593543950335",
        ErrorMessage = "Amount must be greater than zero.")]
    public decimal Amount { get; set; }
}
