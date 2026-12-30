using System.Data;
using Dapper;
using E_Recharge.Models;
using E_Recharge.Repositories.IRepository;

namespace E_Recharge.Repositories;

/// <summary>Database operations for wallet transactions, meter readings and wallet balance using Dapper (SQL Server).</summary>
public class RechargeRepository(IDbConnection db) : IRechargeRepository
{
    private const string InsertWalletTransactionSql = """
        INSERT INTO dbo.WalletTransactions
            (CustomerId, Type, Source, Amount, UnitsConsumed, ReferenceNumber, Description, CreatedAt)
        OUTPUT INSERTED.Id
        VALUES
            (@CustomerId, @Type, @Source, @Amount, @UnitsConsumed, @ReferenceNumber, @Description, @CreatedAt);
        """;

    public Task<Customer?> GetCustomerByIdAsync(int id)
    {
        const string sql = """
            SELECT Id, Name, MobileNumber, Address, MeterNumber, AgentId, IsActive, CreatedAt
            FROM dbo.Customers
            WHERE Id = @Id;
            """;

        return db.QueryFirstOrDefaultAsync<Customer>(sql, new { Id = id });
    }

    public Task<Customer?> GetCustomerByMeterNumberAsync(string meterNumber)
    {
        const string sql = """
            SELECT Id, Name, MobileNumber, Address, MeterNumber, AgentId, IsActive, CreatedAt
            FROM dbo.Customers
            WHERE MeterNumber = @MeterNumber;
            """;

        return db.QueryFirstOrDefaultAsync<Customer>(sql, new { MeterNumber = meterNumber });
    }

    public Task<decimal> GetBalanceAsync(int customerId)
    {
        const string sql = """
            SELECT ISNULL(SUM(Amount), 0)
            FROM dbo.WalletTransactions
            WHERE CustomerId = @CustomerId;
            """;

        return db.ExecuteScalarAsync<decimal>(sql, new { CustomerId = customerId });
    }

    public async Task<List<WalletTransaction>> GetTransactionsAsync(
        int customerId,
        DateTime? fromInclusive,
        DateTime? toExclusive)
    {
        const string sql = """
            SELECT Id, CustomerId, Type, Source, Amount, UnitsConsumed, ReferenceNumber, Description, CreatedAt
            FROM dbo.WalletTransactions
            WHERE CustomerId = @CustomerId
              AND (@FromInclusive IS NULL OR CreatedAt >= @FromInclusive)
              AND (@ToExclusive IS NULL OR CreatedAt < @ToExclusive)
            ORDER BY CreatedAt, Id;
            """;

        var parameters = new DynamicParameters();
        parameters.Add("CustomerId", customerId);
        parameters.Add("FromInclusive", fromInclusive, DbType.DateTime2);
        parameters.Add("ToExclusive", toExclusive, DbType.DateTime2);

        return (await db.QueryAsync<WalletTransaction>(sql, parameters)).ToList();
    }

    public async Task<bool> TransactionReferenceExistsAsync(string referenceNumber)
    {
        const string sql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM dbo.WalletTransactions WHERE ReferenceNumber = @ReferenceNumber
            ) THEN 1 ELSE 0 END;
            """;

        return await db.ExecuteScalarAsync<int>(sql, new { ReferenceNumber = referenceNumber }) == 1;
    }

    public async Task<WalletTransaction> AddTransactionAsync(WalletTransaction transaction)
    {
        var parameters = WalletTransactionParameters(transaction);
        transaction.Id = await db.ExecuteScalarAsync<int>(InsertWalletTransactionSql, parameters);
        return transaction;
    }

    public Task<MeterReading?> GetLatestReadingAsync(int customerId)
    {
        const string sql = """
            SELECT TOP (1)
                Id, CustomerId, PreviousReading, CurrentReading, UnitsConsumed, AmountCharged, ReadingDate
            FROM dbo.MeterReadings
            WHERE CustomerId = @CustomerId
            ORDER BY ReadingDate DESC, Id DESC;
            """;

        return db.QueryFirstOrDefaultAsync<MeterReading>(sql, new { CustomerId = customerId });
    }

    public Task<decimal> GetMonthlyUnitsAsync(int customerId, DateTime monthStart, DateTime nextMonthStart)
    {
        const string sql = """
            SELECT ISNULL(SUM(UnitsConsumed), 0)
            FROM dbo.MeterReadings
            WHERE CustomerId = @CustomerId
              AND ReadingDate >= @MonthStart
              AND ReadingDate < @NextMonthStart;
            """;

        var parameters = new DynamicParameters();
        parameters.Add("CustomerId", customerId);
        parameters.Add("MonthStart", monthStart, DbType.DateTime2);
        parameters.Add("NextMonthStart", nextMonthStart, DbType.DateTime2);

        return db.ExecuteScalarAsync<decimal>(sql, parameters);
    }

    public async Task<MeterReading> AddReadingAsync(MeterReading reading, WalletTransaction? chargeTransaction)
    {
        const string insertReadingSql = """
            INSERT INTO dbo.MeterReadings
                (CustomerId, PreviousReading, CurrentReading, UnitsConsumed, AmountCharged, ReadingDate)
            OUTPUT INSERTED.Id
            VALUES
                (@CustomerId, @PreviousReading, @CurrentReading, @UnitsConsumed, @AmountCharged, @ReadingDate);
            """;

        // A reading and its wallet charge are committed together in one transaction.
        bool openedHere = db.State != ConnectionState.Open;
        if (openedHere)
            db.Open();

        try
        {
            using var transaction = db.BeginTransaction();
            try
            {
                var readingParameters = new DynamicParameters();
                readingParameters.Add("CustomerId", reading.CustomerId);
                readingParameters.Add("PreviousReading", reading.PreviousReading);
                readingParameters.Add("CurrentReading", reading.CurrentReading);
                readingParameters.Add("UnitsConsumed", reading.UnitsConsumed);
                readingParameters.Add("AmountCharged", reading.AmountCharged);
                readingParameters.Add("ReadingDate", reading.ReadingDate, DbType.DateTime2);

                reading.Id = await db.ExecuteScalarAsync<int>(insertReadingSql, readingParameters, transaction);

                if (chargeTransaction is not null)
                {
                    var transactionParameters = WalletTransactionParameters(chargeTransaction);
                    chargeTransaction.Id = await db.ExecuteScalarAsync<int>(
                        InsertWalletTransactionSql, transactionParameters, transaction);
                }

                transaction.Commit();
                return reading;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }
        finally
        {
            if (openedHere)
                db.Close();
        }
    }

    private static DynamicParameters WalletTransactionParameters(WalletTransaction transaction)
    {
        var parameters = new DynamicParameters();
        parameters.Add("CustomerId", transaction.CustomerId);
        parameters.Add("Type", transaction.Type);
        parameters.Add("Source", transaction.Source);
        parameters.Add("Amount", transaction.Amount);
        parameters.Add("UnitsConsumed", transaction.UnitsConsumed);
        parameters.Add("ReferenceNumber", transaction.ReferenceNumber);
        parameters.Add("Description", transaction.Description);
        parameters.Add("CreatedAt", transaction.CreatedAt, DbType.DateTime2);
        return parameters;
    }
}
