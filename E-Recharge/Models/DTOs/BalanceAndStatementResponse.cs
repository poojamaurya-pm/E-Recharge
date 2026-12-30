using E_Recharge.Helpers;
using E_Recharge.Models;

namespace E_Recharge.Models.DTOs;

/// <summary>Current wallet balance, low-balance flag and statement for a date range.</summary>
public class BalanceAndStatementResponse
{
    public int CustomerId { get; set; }
    public string MeterNumber { get; set; } = string.Empty;
    public decimal Balance { get; set; }
    public string BalanceStatus { get; set; } = string.Empty;
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public List<WalletTransactionResponse> Statement { get; set; } = new();

    public static BalanceAndStatementResponse From(
        Customer customer,
        decimal balance,
        List<WalletTransaction> transactions,
        DateTime? fromDate,
        DateTime? toDate) => new()
    {
        CustomerId = customer.Id,
        MeterNumber = customer.MeterNumber,
        Balance = balance,
        BalanceStatus = WalletHelper.GetBalanceStatus(balance),
        FromDate = fromDate,
        ToDate = toDate,
        Statement = transactions.Select(WalletTransactionResponse.From).ToList()
    };
}
