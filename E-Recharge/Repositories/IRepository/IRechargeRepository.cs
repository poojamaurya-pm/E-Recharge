using E_Recharge.Models;

namespace E_Recharge.Repositories.IRepository;

public interface IRechargeRepository
{
    Task<Customer?> GetCustomerByIdAsync(int id);
    Task<Customer?> GetCustomerByMeterNumberAsync(string meterNumber);
    Task<decimal> GetBalanceAsync(int customerId);
    Task<List<WalletTransaction>> GetTransactionsAsync(int customerId, DateTime? fromInclusive, DateTime? toExclusive);
    Task<bool> TransactionReferenceExistsAsync(string referenceNumber);
    Task<WalletTransaction> AddTransactionAsync(WalletTransaction transaction);
    Task<MeterReading?> GetLatestReadingAsync(int customerId);
    Task<decimal> GetMonthlyUnitsAsync(int customerId, DateTime monthStart, DateTime nextMonthStart);
    Task<MeterReading> AddReadingAsync(MeterReading reading, WalletTransaction? chargeTransaction);
}
