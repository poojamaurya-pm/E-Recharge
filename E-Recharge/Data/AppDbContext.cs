using E_Recharge.Models;
using Microsoft.EntityFrameworkCore;

namespace E_Recharge.Data;

/// <summary>EF Core database context for the E-Recharge API (Customers, Users, Roles, MeterReadings, WalletTransactions).</summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<MeterReading> MeterReadings => Set<MeterReading>();
    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Only real database entities (Customers, Roles, Users) are configured as tables here.
        // DTOs in Models/DTOs are not entities and are never part of the EF model.

        // ---------------- Customers ----------------
        modelBuilder.Entity<Customer>(entity =>
        {
            entity.ToTable("Customers");
            entity.HasKey(c => c.Id);

            entity.Property(c => c.Name).IsRequired().HasMaxLength(100);
            entity.Property(c => c.MobileNumber).IsRequired().HasMaxLength(15);
            entity.Property(c => c.Address).IsRequired().HasMaxLength(300);
            entity.Property(c => c.MeterNumber).IsRequired().HasMaxLength(50);
            entity.Property(c => c.AgentId).IsRequired();

            // One customer per meter number.
            entity.HasIndex(c => c.MeterNumber).IsUnique();

            entity.Property(c => c.CreatedAt).HasDefaultValueSql("SYSDATETIME()");

            // Each customer belongs to one Agent (Users.Id where RoleId = 2).
            entity.HasOne(c => c.Agent)
                  .WithMany()
                  .HasForeignKey(c => c.AgentId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // ---------------- MeterReadings ----------------
        modelBuilder.Entity<MeterReading>(entity =>
        {
            entity.ToTable("MeterReadings");
            entity.HasKey(r => r.Id);

            entity.Property(r => r.PreviousReading).HasColumnType("decimal(18,3)");
            entity.Property(r => r.CurrentReading).HasColumnType("decimal(18,3)");
            entity.Property(r => r.UnitsConsumed).HasColumnType("decimal(18,3)");
            entity.Property(r => r.AmountCharged).HasColumnType("decimal(18,2)");
            entity.Property(r => r.ReadingDate).HasDefaultValueSql("SYSDATETIME()");

            // Each meter reading belongs to one Customer.
            entity.HasOne(r => r.Customer)
                  .WithMany()
                  .HasForeignKey(r => r.CustomerId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // ---------------- WalletTransactions ----------------
        modelBuilder.Entity<WalletTransaction>(entity =>
        {
            entity.ToTable("WalletTransactions");
            entity.HasKey(t => t.Id);

            entity.Property(t => t.Type).IsRequired().HasMaxLength(20);
            entity.Property(t => t.Source).IsRequired().HasMaxLength(20);
            entity.Property(t => t.Amount).HasColumnType("decimal(18,2)");
            entity.Property(t => t.UnitsConsumed).HasColumnType("decimal(18,3)");
            entity.Property(t => t.ReferenceNumber).IsRequired().HasMaxLength(100);
            entity.HasIndex(t => t.ReferenceNumber).IsUnique();
            entity.Property(t => t.Description).HasMaxLength(300);
            entity.Property(t => t.CreatedAt).HasDefaultValueSql("SYSDATETIME()");

            // Each wallet transaction belongs to one Customer.
            entity.HasOne(t => t.Customer)
                  .WithMany()
                  .HasForeignKey(t => t.CustomerId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // ---------------- Roles (lookup table) ----------------
        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("Roles");
            entity.HasKey(r => r.Id);

            entity.Property(r => r.Name).IsRequired().HasMaxLength(20);
            entity.HasIndex(r => r.Name).IsUnique();

            // Seed the two roles required by the application.
            entity.HasData(
                new Role { Id = 1, Name = "Admin" },
                new Role { Id = 2, Name = "Agent" });
        });

        // ---------------- Users (Admin & Agent login accounts) ----------------
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(u => u.Id);

            entity.Property(u => u.Name).IsRequired().HasMaxLength(100);
            entity.Property(u => u.Email).IsRequired().HasMaxLength(200);
            entity.HasIndex(u => u.Email).IsUnique();          // one account per email

            entity.Property(u => u.PasswordHash).IsRequired().HasMaxLength(400);

            entity.Property(u => u.IsActive).HasDefaultValue(true);
            entity.Property(u => u.CreatedAt).HasDefaultValueSql("SYSDATETIME()");

            // RoleId (Admin / Agent) -> Roles.Id
            entity.HasOne(u => u.Role)
                  .WithMany(r => r.Users)
                  .HasForeignKey(u => u.RoleId)
                  .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
