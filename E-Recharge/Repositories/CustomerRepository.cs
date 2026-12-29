using E_Recharge.Data;
using E_Recharge.Models;
using E_Recharge.Repositories.IRepository;
using Microsoft.EntityFrameworkCore;

namespace E_Recharge.Repositories;

/// <summary>All database operations for Customers using AppDbContext (SQL Server).</summary>
public class CustomerRepository(AppDbContext db) : ICustomerRepository
{
    public async Task<Customer> AddAsync(Customer customer)
    {
        db.Customers.Add(customer);
        await db.SaveChangesAsync();   // INSERT INTO Customers ...
        return customer;               // Id is filled by SQL Server identity
    }

    public async Task<Customer> UpdateAsync(Customer customer)
    {
        db.Customers.Update(customer);
        await db.SaveChangesAsync();   // UPDATE Customers SET ... WHERE Id = @Id
        return customer;
    }

    public Task<List<Customer>> GetAllAsync()
        => db.Customers.AsNoTracking().OrderBy(c => c.Id).ToListAsync();

    public Task<Customer?> GetByIdAsync(int id)
        => db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);

    public Task<List<Customer>> GetByAgentAsync(int agentId)
        => db.Customers.AsNoTracking()
                       .Where(c => c.AgentId == agentId)
                       .OrderBy(c => c.Id)
                       .ToListAsync();

    /// <summary>Duplicate check; when updating, the customer's own row is excluded.</summary>
    public Task<bool> MeterNumberExistsAsync(string meterNumber, int? excludeCustomerId = null)
        => db.Customers.AnyAsync(c =>
            c.MeterNumber == meterNumber &&
            (!excludeCustomerId.HasValue || c.Id != excludeCustomerId.Value));
}
