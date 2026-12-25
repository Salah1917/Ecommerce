using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NotificationService.Api.Entities;

namespace NotificationService.Api.Data.Configurations;

public sealed class NotificationLogConfiguration
    : IEntityTypeConfiguration<NotificationLog>
{
    public void Configure(EntityTypeBuilder<NotificationLog> builder)
    {
        builder.ToTable("notification_logs");

        builder.HasKey(log => log.Id);
        builder.Property(log => log.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(log => log.EventId)
            .HasColumnName("event_id")
            .HasMaxLength(200)
            .IsRequired();

        builder.HasIndex(log => log.EventId).IsUnique();

        builder.Property(log => log.NotificationType)
            .HasColumnName("notification_type")
            .HasMaxLength(80)
            .IsRequired();

        builder.Property(log => log.UserId).HasColumnName("user_id");

        builder.Property(log => log.Recipient)
            .HasColumnName("recipient")
            .HasMaxLength(320)
            .IsRequired();

        builder.Property(log => log.Subject)
            .HasColumnName("subject")
            .HasMaxLength(400)
            .IsRequired();

        builder.Property(log => log.Channel)
            .HasColumnName("channel")
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(log => log.IsPromotional).HasColumnName("is_promotional");

        builder.Property(log => log.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(log => log.ProviderMessageId)
            .HasColumnName("provider_message_id")
            .HasMaxLength(400);

        builder.Property(log => log.Error)
            .HasColumnName("error")
            .HasMaxLength(2000);

        builder.Property(log => log.CreatedAt).HasColumnName("created_at");
        builder.Property(log => log.SentAt).HasColumnName("sent_at");

        builder.HasIndex(log => new { log.UserId, log.CreatedAt });
    }
}
