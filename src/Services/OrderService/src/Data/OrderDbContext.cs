using MassTransit;
using Microsoft.EntityFrameworkCore;
using OrderService.Api.Entities;

namespace OrderService.Api.Data;

/// <summary>
/// Order Service database (<c>OrderDb</c>). Owns orders, order snapshots,
/// status audit history, checkout saga state, idempotency records, and the
/// MassTransit outbox/inbox tables.
/// </summary>
public sealed class OrderDbContext : DbContext
{
    public OrderDbContext(DbContextOptions<OrderDbContext> options)
        : base(options)
    {
    }

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    public DbSet<OrderStatusHistory> StatusHistory => Set<OrderStatusHistory>();

    public DbSet<OrderSagaState> SagaStates => Set<OrderSagaState>();

    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrderDbContext).Assembly);

        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}
