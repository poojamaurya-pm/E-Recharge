using E_Recharge.Data;
using E_Recharge.Models;
using E_Recharge.Repositories.IRepository;
using Microsoft.EntityFrameworkCore;

namespace E_Recharge.Repositories;

/// <summary>All database operations for Users (Admin and Agent accounts).</summary>
public class UserRepository(AppDbContext db) : IUserRepository
{
    public async Task<User> AddAsync(User user)
    {
        db.Users.Add(user);
        await db.SaveChangesAsync();   // INSERT INTO Users ...
        return user;                   // Id is filled by SQL Server identity
    }

    public Task<User?> GetByIdAsync(int id)
        => db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);

    /// <summary>Used by login; includes Role so the token can carry the role name.</summary>
    public Task<User?> GetByEmailAsync(string email)
        => db.Users.AsNoTracking()
                   .Include(u => u.Role)
                   .FirstOrDefaultAsync(u => u.Email == email);

    public Task<bool> EmailExistsAsync(string email)
        => db.Users.AnyAsync(u => u.Email == email);

    public Task<bool> RoleExistsAsync(int roleId)
        => db.Roles.AnyAsync(r => r.Id == roleId);
}
