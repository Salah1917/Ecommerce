using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UserService.Api.Entities;

namespace UserService.Api.Data.Configurations;

public sealed class AddressConfiguration : IEntityTypeConfiguration<Address>
{
    public void Configure(EntityTypeBuilder<Address> builder)
    {
        builder.ToTable("addresses");

        builder.HasKey(address => address.Id);
        builder.Property(address => address.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(address => address.UserId).HasColumnName("user_id");
        builder.HasIndex(address => address.UserId);

        builder.Property(address => address.Label).HasColumnName("label").HasMaxLength(60).IsRequired();
        builder.Property(address => address.Street).HasColumnName("street").HasMaxLength(300).IsRequired();
        builder.Property(address => address.City).HasColumnName("city").HasMaxLength(120).IsRequired();
        builder.Property(address => address.State).HasColumnName("state").HasMaxLength(120).IsRequired();
        builder.Property(address => address.Zip).HasColumnName("zip").HasMaxLength(30).IsRequired();
        builder.Property(address => address.Country).HasColumnName("country").HasMaxLength(120).IsRequired();
        builder.Property(address => address.IsDefault).HasColumnName("is_default");
        builder.Property(address => address.CreatedAt).HasColumnName("created_at");
        builder.Property(address => address.UpdatedAt).HasColumnName("updated_at");
    }
}
