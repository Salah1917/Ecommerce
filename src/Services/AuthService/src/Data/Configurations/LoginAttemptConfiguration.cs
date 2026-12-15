using AuthService.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuthService.Api.Data.Configurations;

public sealed class LoginAttemptConfiguration : IEntityTypeConfiguration<LoginAttempt>
{
    public void Configure(EntityTypeBuilder<LoginAttempt> builder)
    {
        builder.ToTable("login_attempts");

        builder.HasKey(attempt => attempt.Id);
        builder.Property(attempt => attempt.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(attempt => attempt.UserId).HasColumnName("user_id");
        builder.HasIndex(attempt => attempt.UserId);

        builder.Property(attempt => attempt.Email)
            .HasColumnName("email")
            .HasMaxLength(320)
            .IsRequired();

        builder.Property(attempt => attempt.IpAddress)
            .HasColumnName("ip_address")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(attempt => attempt.UserAgent)
            .HasColumnName("user_agent")
            .HasMaxLength(512);

        builder.Property(attempt => attempt.Outcome)
            .HasColumnName("outcome")
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(attempt => attempt.AttemptedAt).HasColumnName("attempted_at");
        builder.HasIndex(attempt => attempt.AttemptedAt);
    }
}
