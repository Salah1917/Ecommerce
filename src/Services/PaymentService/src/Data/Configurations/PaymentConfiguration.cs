using Ecommerce.Contracts.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PaymentService.Api.Entities;

namespace PaymentService.Api.Data.Configurations;

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments");

        builder.HasKey(payment => payment.Id);
        builder.Property(payment => payment.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(payment => payment.OrderId).HasColumnName("order_id");
        builder.HasIndex(payment => payment.OrderId);

        builder.Property(payment => payment.UserId).HasColumnName("user_id");
        builder.HasIndex(payment => payment.UserId);

        builder.Property(payment => payment.Amount)
            .HasColumnName("amount")
            .HasPrecision(18, 2);

        builder.Property(payment => payment.Currency)
            .HasColumnName("currency")
            .HasMaxLength(3)
            .IsRequired();

        builder.Property(payment => payment.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(payment => payment.Provider)
            .HasColumnName("provider")
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(payment => payment.PaymentIntentId)
            .HasColumnName("payment_intent_id")
            .HasMaxLength(120);

        builder.HasIndex(payment => payment.PaymentIntentId).IsUnique();

        builder.Property(payment => payment.ClientSecret)
            .HasColumnName("client_secret")
            .HasMaxLength(255);

        builder.Property(payment => payment.Last4)
            .HasColumnName("last4")
            .HasMaxLength(4);

        builder.Property(payment => payment.FailureReason)
            .HasColumnName("failure_reason")
            .HasMaxLength(300);

        builder.Property(payment => payment.CreatedAt).HasColumnName("created_at");
        builder.Property(payment => payment.UpdatedAt).HasColumnName("updated_at");
        builder.Property(payment => payment.SucceededAt).HasColumnName("succeeded_at");
        builder.Property(payment => payment.FailedAt).HasColumnName("failed_at");

        builder.HasMany(payment => payment.Refunds)
            .WithOne(refund => refund.Payment)
            .HasForeignKey(refund => refund.PaymentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
