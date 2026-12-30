using System.ComponentModel.DataAnnotations;

namespace E_Recharge.Models.DTOs;

/// <summary>Request for a logged-in customer's online top-up.</summary>
public class OnlineTopUpRequest
{
    [Range(typeof(decimal), "0.01", "79228162514264337593543950335",
        ErrorMessage = "Amount must be greater than zero.")]
    public decimal Amount { get; set; }

    [Required(ErrorMessage = "Payment reference is required.")]
    [StringLength(100)]
    public string PaymentReference { get; set; } = string.Empty;
}
