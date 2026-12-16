using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductService.Api.Entities;

namespace ProductService.Api.Data.Configurations;

public sealed class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> builder)
    {
        builder.ToTable("product_images");

        builder.HasKey(image => image.Id);
        builder.Property(image => image.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(image => image.ProductId).HasColumnName("product_id");
        builder.HasIndex(image => image.ProductId);

        builder.Property(image => image.Url)
            .HasColumnName("url")
            .HasMaxLength(2048)
            .IsRequired();

        builder.Property(image => image.AltText)
            .HasColumnName("alt_text")
            .HasMaxLength(300);

        builder.Property(image => image.SortOrder).HasColumnName("sort_order");
    }
}
