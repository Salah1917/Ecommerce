using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderService.Api.Entities;

namespace OrderService.Api.Data.Configurations;

public sealed class IdempotencyRecordConfiguration
    : IEntityTypeConfiguration<IdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        builder.ToTable("idempotency_records");

        builder.HasKey(record => record.Id);
        builder.Property(record => record.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(record => record.UserId).HasColumnName("user_id");

        builder.Property(record => record.Key)
            .HasColumnName("key")
            .HasMaxLength(120)
            .IsRequired();

        builder.HasIndex(record => new { record.UserId, record.Key }).IsUnique();

        builder.Property(record => record.RequestHash)
            .HasColumnName("request_hash")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(record => record.OrderId).HasColumnName("order_id");

        builder.Property(record => record.ResponseJson)
            .HasColumnName("response_json")
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.Property(record => record.CreatedAt).HasColumnName("created_at");
    }
}
