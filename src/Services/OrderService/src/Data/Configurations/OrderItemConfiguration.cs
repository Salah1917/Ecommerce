using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderService.Api.Entities;

namespace OrderService.Api.Data.Configurations;

public sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("order_items");

        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(item => item.OrderId).HasColumnName("order_id");
        builder.HasIndex(item => item.OrderId);

        builder.Property(item => item.ProductId).HasColumnName("product_id");
        builder.Property(item => item.VariantId).HasColumnName("variant_id");
        builder.HasIndex(item => item.VariantId);

        builder.Property(item => item.ProductName)
            .HasColumnName("product_name")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(item => item.VariantLabel)
            .HasColumnName("variant_label")
            .HasMaxLength(120)
            .IsRequired();

        builder.Property(item => item.Sku)
            .HasColumnName("sku")
            .HasMaxLength(80);

        builder.Property(item => item.Quantity).HasColumnName("quantity");

        builder.Property(item => item.UnitPrice)
            .HasColumnName("unit_price")
            .HasPrecision(18, 2);

        builder.Property(item => item.LineTotal)
            .HasColumnName("line_total")
            .HasPrecision(18, 2);
    }
}
