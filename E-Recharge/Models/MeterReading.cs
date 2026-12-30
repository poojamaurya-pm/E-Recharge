using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace E_Recharge.Models;

/// <summary>Meter reading recorded for a customer; total kWh reading at the time of reporting.</summary>
public class MeterReading
{
    [Key]
    public int Id { get; set; }

    public int CustomerId { get; set; }

    [ForeignKey(nameof(CustomerId))]
    [JsonIgnore]
    public Customer? Customer { get; set; }

    /// <summary>Previous total reading; null for the first baseline reading.</summary>
    public decimal? PreviousReading { get; set; }

    public decimal CurrentReading { get; set; }

    public decimal UnitsConsumed { get; set; }

    public decimal AmountCharged { get; set; }

    public DateTime ReadingDate { get; set; } = DateTime.Now;
}
