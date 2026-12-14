using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UserService.Api.Entities;

namespace UserService.Api.Data.Configurations;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("audit_logs");

        builder.HasKey(log => log.Id);
        builder.Property(log => log.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(log => log.UserId).HasColumnName("user_id");
        builder.HasIndex(log => log.UserId);

        builder.Property(log => log.ActorId).HasColumnName("actor_id");
        builder.Property(log => log.Action).HasColumnName("action").HasMaxLength(120).IsRequired();
        builder.Property(log => log.Details).HasColumnName("details").HasMaxLength(4000);
        builder.Property(log => log.CreatedAt).HasColumnName("created_at");
    }
}
