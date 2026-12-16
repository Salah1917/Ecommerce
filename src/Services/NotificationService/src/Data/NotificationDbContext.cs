using MassTransit;
using Microsoft.EntityFrameworkCore;
using NotificationService.Api.Entities;

namespace NotificationService.Api.Data;

/// <summary>
/// Notification Service database (<c>NotificationDb</c>). Owns delivery logs,
/// user preferences, and the MassTransit outbox/inbox tables.
/// </summary>
public sealed class NotificationDbContext : DbContext
{
    public NotificationDbContext(DbContextOptions<NotificationDbContext> options)
        : base(options)
    {
    }

    public DbSet<NotificationLog> NotificationLogs => Set<NotificationLog>();

    public DbSet<NotificationPreference> NotificationPreferences =>
        Set<NotificationPreference>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(NotificationDbContext).Assembly);

        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}
