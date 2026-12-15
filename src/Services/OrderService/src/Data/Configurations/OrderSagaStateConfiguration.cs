using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderService.Api.Entities;

namespace OrderService.Api.Data.Configurations;

public sealed class OrderSagaStateConfiguration
    : IEntityTypeConfiguration<OrderSagaState>
{
    public void Configure(EntityTypeBuilder<OrderSagaState> builder)
    {
        builder.ToTable("order_saga_states");

        builder.HasKey(saga => saga.Id);
        builder.Property(saga => saga.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(saga => saga.OrderId).HasColumnName("order_id");
        builder.HasIndex(saga => saga.OrderId).IsUnique();

        builder.Property(saga => saga.State)
            .HasColumnName("state")
            .HasConversion<string>()
            .HasMaxLength(30)
            .IsRequired();

        builder.HasIndex(saga => new { saga.State, saga.ExpiresAt });

        builder.Property(saga => saga.ExpiresAt).HasColumnName("expires_at");
        builder.Property(saga => saga.CreatedAt).HasColumnName("created_at");
        builder.Property(saga => saga.UpdatedAt).HasColumnName("updated_at");
        builder.Property(saga => saga.CompletedAt).HasColumnName("completed_at");

        builder.Property(saga => saga.FailureReason)
            .HasColumnName("failure_reason")
            .HasMaxLength(300);

        builder.HasOne(saga => saga.Order)
            .WithOne()
            .HasForeignKey<OrderSagaState>(saga => saga.OrderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
