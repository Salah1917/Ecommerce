using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductService.Api.Entities;

namespace ProductService.Api.Data.Configurations;

public sealed class ProductVariantConfiguration
    : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> builder)
    {
        builder.ToTable("product_variants");

        builder.HasKey(variant => variant.Id);
        builder.Property(variant => variant.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(variant => variant.ProductId).HasColumnName("product_id");
        builder.HasIndex(variant => variant.ProductId);

        builder.Property(variant => variant.Sku)
            .HasColumnName("sku")
            .HasMaxLength(80)
            .IsRequired();

        builder.HasIndex(variant => variant.Sku).IsUnique();

        builder.Property(variant => variant.Size).HasColumnName("size").HasMaxLength(40);
        builder.Property(variant => variant.Color).HasColumnName("color").HasMaxLength(40);

        builder.Property(variant => variant.Price)
            .HasColumnName("price")
            .HasPrecision(18, 2);

        builder.Property(variant => variant.Stock).HasColumnName("stock");
        builder.Property(variant => variant.CreatedAt).HasColumnName("created_at");
        builder.Property(variant => variant.UpdatedAt).HasColumnName("updated_at");
    }
}
