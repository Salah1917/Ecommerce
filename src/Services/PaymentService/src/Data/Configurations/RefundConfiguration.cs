using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PaymentService.Api.Entities;

namespace PaymentService.Api.Data.Configurations;

public sealed class RefundConfiguration : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.ToTable("refunds");

        builder.HasKey(refund => refund.Id);
        builder.Property(refund => refund.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(refund => refund.PaymentId).HasColumnName("payment_id");
        builder.HasIndex(refund => refund.PaymentId);

        builder.Property(refund => refund.ProviderRefundId)
            .HasColumnName("provider_refund_id")
            .HasMaxLength(120);

        builder.HasIndex(refund => refund.ProviderRefundId);

        builder.Property(refund => refund.Amount)
            .HasColumnName("amount")
            .HasPrecision(18, 2);

        builder.Property(refund => refund.Currency)
            .HasColumnName("currency")
            .HasMaxLength(3)
            .IsRequired();

        builder.Property(refund => refund.Reason)
            .HasColumnName("reason")
            .HasMaxLength(300);

        builder.Property(refund => refund.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(refund => refund.CreatedAt).HasColumnName("created_at");
        builder.Property(refund => refund.CompletedAt).HasColumnName("completed_at");
    }
}
