using System.ComponentModel.DataAnnotations;

namespace E_Recharge.Models.DTOs;

/// <summary>Request body for POST api/Customer/Login.</summary>
public class CustomerLoginRequest
{
    [Required(ErrorMessage = "Mobile number is required.")]
    [StringLength(15)]
    public string MobileNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "Meter number is required.")]
    [StringLength(50)]
    public string MeterNumber { get; set; } = string.Empty;
}
