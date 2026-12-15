using MassTransit;
using Microsoft.EntityFrameworkCore;
using UserService.Api.Entities;

namespace UserService.Api.Data;

/// <summary>
/// User Service database (<c>UserDb</c>). Owns profiles, addresses, audit logs, and
/// the MassTransit outbox/inbox tables. No cross-database foreign keys.
/// </summary>
public sealed class UserDbContext : DbContext
{
    public UserDbContext(DbContextOptions<UserDbContext> options)
        : base(options)
    {
    }

    public DbSet<UserProfile> Users => Set<UserProfile>();

    public DbSet<Address> Addresses => Set<Address>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(UserDbContext).Assembly);

        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}
