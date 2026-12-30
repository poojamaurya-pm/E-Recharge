using E_Recharge.Helpers;
using E_Recharge.Models;

namespace E_Recharge.Models.DTOs;

/// <summary>Result of processing a meter reading and charging the customer's wallet.</summary>
public class MeterReadingResponse
{
    public int ReadingId { get; set; }
    public int CustomerId { get; set; }
    public string MeterNumber { get; set; } = string.Empty;
    public bool IsInitialReading { get; set; }
    public decimal? PreviousReading { get; set; }
    public decimal CurrentReading { get; set; }
    public decimal UnitsConsumed { get; set; }
    public decimal MonthlyUnits { get; set; }
    public decimal AmountCharged { get; set; }
    public decimal Balance { get; set; }
    public string BalanceStatus { get; set; } = string.Empty;
    public DateTime ReadingDate { get; set; }

    public static MeterReadingResponse From(
        MeterReading reading,
        Customer customer,
        decimal balance,
        bool isInitialReading,
        decimal monthlyUnits) => new()
    {
        ReadingId = reading.Id,
        CustomerId = customer.Id,
        MeterNumber = customer.MeterNumber,
        IsInitialReading = isInitialReading,
        PreviousReading = reading.PreviousReading,
        CurrentReading = reading.CurrentReading,
        UnitsConsumed = reading.UnitsConsumed,
        MonthlyUnits = monthlyUnits,
        AmountCharged = reading.AmountCharged,
        Balance = balance,
        BalanceStatus = WalletHelper.GetBalanceStatus(balance),
        ReadingDate = reading.ReadingDate
    };
}
