using AuthService.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuthService.Api.Data.Configurations;

public sealed class OtpCodeConfiguration : IEntityTypeConfiguration<OtpCode>
{
    public void Configure(EntityTypeBuilder<OtpCode> builder)
    {
        builder.ToTable("otp_codes");

        builder.HasKey(otp => otp.Id);
        builder.Property(otp => otp.Id).HasColumnName("id").ValueGeneratedNever();

        builder.Property(otp => otp.UserId).HasColumnName("user_id");
        builder.HasIndex(otp => otp.UserId);

        builder.Property(otp => otp.CodeHash)
            .HasColumnName("code_hash")
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(otp => otp.Purpose)
            .HasColumnName("purpose")
            .HasMaxLength(60)
            .IsRequired();

        builder.Property(otp => otp.CreatedAt).HasColumnName("created_at");
        builder.Property(otp => otp.ExpiresAt).HasColumnName("expires_at");
        builder.Property(otp => otp.AttemptCount).HasColumnName("attempt_count");
        builder.Property(otp => otp.ConsumedAt).HasColumnName("consumed_at");

        builder.HasOne<UserIdentity>()
            .WithMany()
            .HasForeignKey(otp => otp.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
