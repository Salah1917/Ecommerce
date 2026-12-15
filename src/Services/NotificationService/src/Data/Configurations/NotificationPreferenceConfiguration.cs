using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NotificationService.Api.Entities;

namespace NotificationService.Api.Data.Configurations;

public sealed class NotificationPreferenceConfiguration
    : IEntityTypeConfiguration<NotificationPreference>
{
    public void Configure(EntityTypeBuilder<NotificationPreference> builder)
    {
        builder.ToTable("notification_preferences");

        builder.HasKey(preference => preference.Id);
        builder.Property(preference => preference.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(preference => preference.UserId)
            .HasColumnName("user_id")
            .IsRequired();

        builder.HasIndex(preference => preference.UserId).IsUnique();

        builder.Property(preference => preference.RecipientEmail)
            .HasColumnName("recipient_email")
            .HasMaxLength(320);

        builder.Property(preference => preference.EmailOrderUpdates)
            .HasColumnName("email_order_updates")
            .HasDefaultValue(true);

        builder.Property(preference => preference.EmailPromotions)
            .HasColumnName("email_promotions")
            .HasDefaultValue(true);

        builder.Property(preference => preference.SmsAlerts)
            .HasColumnName("sms_alerts")
            .HasDefaultValue(false);

        builder.Property(preference => preference.UpdatedAt)
            .HasColumnName("updated_at");
    }
}
