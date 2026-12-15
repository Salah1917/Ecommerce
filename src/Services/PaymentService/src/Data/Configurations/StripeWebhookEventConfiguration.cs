using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PaymentService.Api.Entities;

namespace PaymentService.Api.Data.Configurations;

public sealed class StripeWebhookEventConfiguration
    : IEntityTypeConfiguration<StripeWebhookEvent>
{
    public void Configure(EntityTypeBuilder<StripeWebhookEvent> builder)
    {
        builder.ToTable("stripe_webhook_events");

        builder.HasKey(webhook => webhook.Id);
        builder.Property(webhook => webhook.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(webhook => webhook.StripeEventId)
            .HasColumnName("stripe_event_id")
            .HasMaxLength(120)
            .IsRequired();

        builder.HasIndex(webhook => webhook.StripeEventId).IsUnique();

        builder.Property(webhook => webhook.EventType)
            .HasColumnName("event_type")
            .HasMaxLength(80)
            .IsRequired();

        builder.Property(webhook => webhook.ProcessedAt).HasColumnName("processed_at");
    }
}
