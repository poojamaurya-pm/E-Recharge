using System.Data;
using Dapper;
using E_Recharge.Models;
using E_Recharge.Repositories.IRepository;

namespace E_Recharge.Repositories;

/// <summary>All database operations for Users (Admin and Agent accounts) using Dapper (SQL Server).</summary>
public class UserRepository(IDbConnection db) : IUserRepository
{
    public async Task<User> AddAsync(User user)
    {
        const string sql = """
            INSERT INTO dbo.Users (Name, Email, PasswordHash, RoleId, IsActive, CreatedAt)
            OUTPUT INSERTED.Id
            VALUES (@Name, @Email, @PasswordHash, @RoleId, @IsActive, @CreatedAt);
            """;

        var parameters = new DynamicParameters();
        parameters.Add("Name", user.Name);
        parameters.Add("Email", user.Email);
        parameters.Add("PasswordHash", user.PasswordHash);
        parameters.Add("RoleId", user.RoleId);
        parameters.Add("IsActive", user.IsActive);
        parameters.Add("CreatedAt", user.CreatedAt, DbType.DateTime2);

        user.Id = await db.ExecuteScalarAsync<int>(sql, parameters); // Id is filled by SQL Server identity
        return user;
    }

    public Task<User?> GetByIdAsync(int id)
    {
        const string sql = """
            SELECT Id, Name, Email, PasswordHash, RoleId, IsActive, CreatedAt
            FROM dbo.Users
            WHERE Id = @Id;
            """;

        return db.QueryFirstOrDefaultAsync<User>(sql, new { Id = id });
    }

    /// <summary>Used by login; includes Role so the token can carry the role name.</summary>
    public async Task<User?> GetByEmailAsync(string email)
    {
        const string userSql = """
            SELECT Id, Name, Email, PasswordHash, RoleId, IsActive, CreatedAt
            FROM dbo.Users
            WHERE Email = @Email;
            """;

        User? user = await db.QueryFirstOrDefaultAsync<User>(userSql, new { Email = email });
        if (user is null)
            return null;

        const string roleSql = """
            SELECT Id, Name
            FROM dbo.Roles
            WHERE Id = @RoleId;
            """;
        user.Role = await db.QueryFirstOrDefaultAsync<Role>(roleSql, new { user.RoleId });
        return user;
    }

    public async Task<bool> EmailExistsAsync(string email)
    {
        const string sql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM dbo.Users WHERE Email = @Email
            ) THEN 1 ELSE 0 END;
            """;

        return await db.ExecuteScalarAsync<int>(sql, new { Email = email }) == 1;
    }

    public async Task<bool> RoleExistsAsync(int roleId)
    {
        const string sql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM dbo.Roles WHERE Id = @RoleId
            ) THEN 1 ELSE 0 END;
            """;

        return await db.ExecuteScalarAsync<int>(sql, new { RoleId = roleId }) == 1;
    }
}
