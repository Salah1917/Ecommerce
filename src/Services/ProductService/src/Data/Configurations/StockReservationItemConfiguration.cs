using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductService.Api.Entities;

namespace ProductService.Api.Data.Configurations;

public sealed class StockReservationItemConfiguration
    : IEntityTypeConfiguration<StockReservationItem>
{
    public void Configure(EntityTypeBuilder<StockReservationItem> builder)
    {
        builder.ToTable("stock_reservation_items");

        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(item => item.ReservationId).HasColumnName("reservation_id");
        builder.Property(item => item.VariantId).HasColumnName("variant_id");
        builder.Property(item => item.ProductId).HasColumnName("product_id");
        builder.Property(item => item.Quantity).HasColumnName("quantity");

        builder.Property(item => item.UnitPrice)
            .HasColumnName("unit_price")
            .HasPrecision(18, 2);

        builder.HasIndex(item => item.VariantId);
    }
}
