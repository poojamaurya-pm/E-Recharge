using System.Data;
using Dapper;
using E_Recharge.Models;
using E_Recharge.Repositories.IRepository;

namespace E_Recharge.Repositories;

/// <summary>All database operations for Customers using Dapper (SQL Server).</summary>
public class CustomerRepository(IDbConnection db) : ICustomerRepository
{
    public async Task<Customer> AddAsync(Customer customer)
    {
        const string sql = """
            INSERT INTO dbo.Customers (Name, MobileNumber, Address, MeterNumber, AgentId, IsActive, CreatedAt)
            OUTPUT INSERTED.Id
            VALUES (@Name, @MobileNumber, @Address, @MeterNumber, @AgentId, @IsActive, @CreatedAt);
            """;

        var parameters = new DynamicParameters();
        parameters.Add("Name", customer.Name);
        parameters.Add("MobileNumber", customer.MobileNumber);
        parameters.Add("Address", customer.Address);
        parameters.Add("MeterNumber", customer.MeterNumber);
        parameters.Add("AgentId", customer.AgentId);
        parameters.Add("IsActive", customer.IsActive);
        parameters.Add("CreatedAt", customer.CreatedAt, DbType.DateTime2);

        customer.Id = await db.ExecuteScalarAsync<int>(sql, parameters); // Id is filled by SQL Server identity
        return customer;
    }

    public async Task<Customer> UpdateAsync(Customer customer)
    {
        const string sql = """
            UPDATE dbo.Customers
            SET Name = @Name,
                MobileNumber = @MobileNumber,
                Address = @Address,
                MeterNumber = @MeterNumber,
                AgentId = @AgentId,
                IsActive = @IsActive
            WHERE Id = @Id;
            """;

        await db.ExecuteAsync(sql, customer);
        return customer;
    }

    public async Task<List<Customer>> GetAllAsync()
    {
        const string sql = """
            SELECT Id, Name, MobileNumber, Address, MeterNumber, AgentId, IsActive, CreatedAt
            FROM dbo.Customers
            ORDER BY Id;
            """;

        return (await db.QueryAsync<Customer>(sql)).ToList();
    }

    public Task<Customer?> GetByIdAsync(int id)
    {
        const string sql = """
            SELECT Id, Name, MobileNumber, Address, MeterNumber, AgentId, IsActive, CreatedAt
            FROM dbo.Customers
            WHERE Id = @Id;
            """;

        return db.QueryFirstOrDefaultAsync<Customer>(sql, new { Id = id });
    }

    public Task<Customer?> GetByLoginAsync(string mobileNumber, string meterNumber)
    {
        const string sql = """
            SELECT Id, Name, MobileNumber, Address, MeterNumber, AgentId, IsActive, CreatedAt
            FROM dbo.Customers
            WHERE MobileNumber = @MobileNumber AND MeterNumber = @MeterNumber;
            """;

        return db.QueryFirstOrDefaultAsync<Customer>(
            sql,
            new { MobileNumber = mobileNumber, MeterNumber = meterNumber });
    }

    public async Task<List<Customer>> GetByAgentAsync(int agentId)
    {
        const string sql = """
            SELECT Id, Name, MobileNumber, Address, MeterNumber, AgentId, IsActive, CreatedAt
            FROM dbo.Customers
            WHERE AgentId = @AgentId
            ORDER BY Id;
            """;

        return (await db.QueryAsync<Customer>(sql, new { AgentId = agentId })).ToList();
    }

    /// <summary>Duplicate check; when updating, the customer's own row is excluded.</summary>
    public async Task<bool> MeterNumberExistsAsync(string meterNumber, int? excludeCustomerId = null)
    {
        const string sql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM dbo.Customers
                WHERE MeterNumber = @MeterNumber AND Id <> @ExcludeCustomerId
            ) THEN 1 ELSE 0 END;
            """;

        int exists = await db.ExecuteScalarAsync<int>(
            sql,
            new { MeterNumber = meterNumber, ExcludeCustomerId = excludeCustomerId ?? 0 });
        return exists == 1;
    }
}
