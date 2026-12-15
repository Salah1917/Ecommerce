using MassTransit;
using Microsoft.EntityFrameworkCore;
using ProductService.Api.Entities;

namespace ProductService.Api.Data;

/// <summary>
/// Product Service database (<c>ProductDb</c>). Owns the catalog, categories,
/// variant stock, reservations, and the MassTransit outbox/inbox tables.
/// </summary>
public sealed class ProductDbContext : DbContext
{
    public ProductDbContext(DbContextOptions<ProductDbContext> options)
        : base(options)
    {
    }

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<ProductVariant> Variants => Set<ProductVariant>();

    public DbSet<ProductImage> Images => Set<ProductImage>();

    public DbSet<StockReservation> StockReservations => Set<StockReservation>();

    public DbSet<StockReservationItem> StockReservationItems =>
        Set<StockReservationItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ProductDbContext).Assembly);

        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}
