using System.ComponentModel.DataAnnotations;

namespace E_Recharge.Models.DTOs;

/// <summary>Request from a meter containing its total reading so far in kWh.</summary>
public class MeterReadingRequest
{
    [Required(ErrorMessage = "Meter number is required.")]
    [StringLength(50)]
    public string MeterNumber { get; set; } = string.Empty;

    [Range(typeof(decimal), "0", "79228162514264337593543950335",
        ErrorMessage = "Reading cannot be negative.")]
    public decimal Reading { get; set; }
}
