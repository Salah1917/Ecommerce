using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderService.Api.Entities;

namespace OrderService.Api.Data.Configurations;

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");

        builder.HasKey(order => order.Id);
        builder.Property(order => order.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(order => order.UserId).HasColumnName("user_id");
        builder.HasIndex(order => new { order.UserId, order.CreatedAt });

        builder.Property(order => order.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(30)
            .IsRequired();

        builder.HasIndex(order => new { order.Status, order.CreatedAt });

        builder.Property(order => order.Subtotal)
            .HasColumnName("subtotal")
            .HasPrecision(18, 2);

        builder.Property(order => order.Discount)
            .HasColumnName("discount")
            .HasPrecision(18, 2);

        builder.Property(order => order.Total)
            .HasColumnName("total")
            .HasPrecision(18, 2);

        builder.Property(order => order.Currency)
            .HasColumnName("currency")
            .HasMaxLength(3)
            .IsRequired();

        builder.Property(order => order.CouponCode)
            .HasColumnName("coupon_code")
            .HasMaxLength(40);

        builder.Property(order => order.ReservationId).HasColumnName("reservation_id");
        builder.HasIndex(order => order.ReservationId);

        builder.Property(order => order.PaymentIntentId)
            .HasColumnName("payment_intent_id")
            .HasMaxLength(120);

        builder.Property(order => order.TrackingNumber)
            .HasColumnName("tracking_number")
            .HasMaxLength(120);

        builder.Property(order => order.Carrier)
            .HasColumnName("carrier")
            .HasMaxLength(60);

        builder.Property(order => order.CancelReason)
            .HasColumnName("cancel_reason")
            .HasMaxLength(300);

        builder.Property(order => order.AddressId).HasColumnName("address_id");
        builder.Property(order => order.AddressLabel)
            .HasColumnName("address_label")
            .HasMaxLength(60);
        builder.Property(order => order.Street)
            .HasColumnName("street")
            .HasMaxLength(200);
        builder.Property(order => order.City)
            .HasColumnName("city")
            .HasMaxLength(120);
        builder.Property(order => order.State)
            .HasColumnName("state")
            .HasMaxLength(120);
        builder.Property(order => order.Zip)
            .HasColumnName("zip")
            .HasMaxLength(30);
        builder.Property(order => order.Country)
            .HasColumnName("country")
            .HasMaxLength(120);

        builder.Property(order => order.CreatedAt).HasColumnName("created_at");
        builder.Property(order => order.UpdatedAt).HasColumnName("updated_at");
        builder.Property(order => order.PaidAt).HasColumnName("paid_at");
        builder.Property(order => order.ShippedAt).HasColumnName("shipped_at");
        builder.Property(order => order.DeliveredAt).HasColumnName("delivered_at");
        builder.Property(order => order.CancelledAt).HasColumnName("cancelled_at");

        builder.HasMany(order => order.Items)
            .WithOne(item => item.Order)
            .HasForeignKey(item => item.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(order => order.StatusHistory)
            .WithOne(history => history.Order)
            .HasForeignKey(history => history.OrderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
