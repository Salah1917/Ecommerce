using System.Net;
using Ecommerce.Contracts.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NotificationService.Api.Data;
using NotificationService.Api.Entities;
using NotificationService.Api.Services;
using NotificationService.Tests.Infrastructure;
using Xunit;

namespace NotificationService.Tests;

public sealed class NotificationFlowTests
{
    private static readonly Guid UserId =
        Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public async Task New_users_get_default_notification_settings()
    {
        using var factory = new NotificationApiFactory();
        var client = new NotificationTestClient(factory);

        var response = await client.GetSettingsAsync(UserId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var settings = (await client.ReadAsync<NotificationSettingsBody>(response))!;

        Assert.True(settings.EmailOrderUpdates);
        Assert.True(settings.EmailPromotions);
        Assert.False(settings.SmsAlerts);
    }

    [Fact]
    public async Task Promotional_and_sms_preferences_are_persisted()
    {
        using var factory = new NotificationApiFactory();
        var client = new NotificationTestClient(factory);

        var update = await client.UpdateSettingsAsync(UserId, new
        {
            email_order_updates = true,
            email_promotions = false,
            sms_alerts = true
        });

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var body = (await client.ReadAsync<NotificationSettingsBody>(update))!;

        Assert.True(body.EmailOrderUpdates);
        Assert.False(body.EmailPromotions);
        Assert.True(body.SmsAlerts);

        var reload = await client.GetSettingsAsync(UserId);
        var persisted = (await client.ReadAsync<NotificationSettingsBody>(reload))!;

        Assert.False(persisted.EmailPromotions);
        Assert.True(persisted.SmsAlerts);
    }

    [Fact]
    public async Task Transactional_preferences_cannot_be_disabled()
    {
        using var factory = new NotificationApiFactory();
        var client = new NotificationTestClient(factory);

        var response = await client.UpdateSettingsAsync(UserId, new
        {
            email_order_updates = false
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);

        var problem = (await client.ReadAsync<ProblemBody>(response))!;

        Assert.Equal(
            "Transactional notifications cannot be disabled.", problem.Detail);

        var reload = await client.GetSettingsAsync(UserId);
        var settings = (await client.ReadAsync<NotificationSettingsBody>(reload))!;

        Assert.True(settings.EmailOrderUpdates);
    }

    [Fact]
    public async Task Transactional_notification_is_sent_even_when_promotions_are_disabled()
    {
        using var factory = new NotificationApiFactory();

        await WithManagerAsync(factory, manager =>
            manager.HandleUserRegisteredAsync(
                new UserRegistered(
                    UserId, "buyer@example.com", "Buyer", DateTimeOffset.UtcNow),
                "evt-welcome",
                CancellationToken.None));

        await SetPromotionsAsync(factory, emailPromotions: false);

        var paid = await WithManagerAsync(factory, manager =>
            manager.HandleOrderPaidAsync(
                new OrderPaid(
                    Guid.NewGuid(),
                    UserId,
                    42.50m,
                    "pi_test",
                    DateTimeOffset.UtcNow),
                "evt-paid",
                CancellationToken.None));

        Assert.True(paid);
        Assert.Contains(
            factory.Email.Sent,
            message => message.To == "buyer@example.com" &&
                       message.Subject == "Payment received");

        var log = await FindLogAsync(factory, "evt-paid");

        Assert.NotNull(log);
        Assert.Equal(NotificationDeliveryStatus.Sent, log!.Status);
        Assert.False(log.IsPromotional);
    }

    [Fact]
    public async Task Promotional_notification_is_skipped_when_user_opts_out()
    {
        using var factory = new NotificationApiFactory();

        await SetPromotionsAsync(factory, emailPromotions: false);

        var sent = await WithManagerAsync(factory, manager =>
            manager.SendPromotionalAsync(
                UserId,
                "buyer@example.com",
                new NotificationContent(
                    "Weekly deals", "<p>Deals</p>", "Deals"),
                "evt-promo",
                CancellationToken.None));

        Assert.False(sent);
        Assert.Empty(factory.Email.Sent);

        var log = await FindLogAsync(factory, "evt-promo");

        Assert.NotNull(log);
        Assert.Equal(NotificationDeliveryStatus.Skipped, log!.Status);
        Assert.Equal("email_promotions_disabled", log.Error);
    }

    [Fact]
    public async Task Duplicate_event_id_is_delivered_once()
    {
        using var factory = new NotificationApiFactory();

        var message = new OtpRequested(
            UserId,
            "buyer@example.com",
            "123456",
            DateTimeOffset.UtcNow.AddMinutes(10));

        var first = await WithManagerAsync(factory, manager =>
            manager.HandleOtpRequestedAsync(
                message, "evt-otp", CancellationToken.None));

        var second = await WithManagerAsync(factory, manager =>
            manager.HandleOtpRequestedAsync(
                message, "evt-otp", CancellationToken.None));

        Assert.True(first);
        Assert.False(second);
        Assert.Single(factory.Email.Sent);

        var logs = await WithDbAsync(factory, db =>
            db.NotificationLogs.CountAsync());

        Assert.Equal(1, logs);
    }

    [Fact]
    public async Task Failed_delivery_is_logged_and_retried_on_redelivery()
    {
        using var factory = new NotificationApiFactory();
        factory.Email.Fail = true;

        var message = new PasswordResetRequested(
            UserId,
            "buyer@example.com",
            "reset-token",
            DateTimeOffset.UtcNow.AddMinutes(30));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            WithManagerAsync(factory, manager =>
                manager.HandlePasswordResetRequestedAsync(
                    message, "evt-reset", CancellationToken.None)));

        var failed = await FindLogAsync(factory, "evt-reset");

        Assert.NotNull(failed);
        Assert.Equal(NotificationDeliveryStatus.Failed, failed!.Status);
        Assert.Contains("SMTP", failed.Error);

        factory.Email.Fail = false;

        var retried = await WithManagerAsync(factory, manager =>
            manager.HandlePasswordResetRequestedAsync(
                message, "evt-reset", CancellationToken.None));

        Assert.True(retried);
        Assert.Single(factory.Email.Sent);

        var sent = await FindLogAsync(factory, "evt-reset");

        Assert.Equal(NotificationDeliveryStatus.Sent, sent!.Status);
        Assert.NotNull(sent.SentAt);
        Assert.NotNull(sent.ProviderMessageId);
    }

    [Fact]
    public async Task Templates_include_otp_and_shipping_details()
    {
        using var factory = new NotificationApiFactory();

        await WithManagerAsync(factory, manager =>
            manager.HandleOtpRequestedAsync(
                new OtpRequested(
                    UserId,
                    "buyer@example.com",
                    "654321",
                    DateTimeOffset.UtcNow.AddMinutes(10)),
                "evt-otp-template",
                CancellationToken.None));

        var orderId = Guid.NewGuid();

        await WithManagerAsync(factory, manager =>
            manager.HandleOrderShippedAsync(
                new OrderShipped(
                    orderId,
                    UserId,
                    "TRK-9000",
                    "UPS",
                    DateTimeOffset.UtcNow),
                "evt-shipped-template",
                CancellationToken.None));

        var otp = Assert.Single(
            factory.Email.Sent,
            message => message.Subject == "Your verification code");

        Assert.Contains("654321", otp.HtmlBody);
        Assert.Contains("654321", otp.TextBody);

        var shipped = Assert.Single(
            factory.Email.Sent,
            message => message.Subject == "Your order is on the way");

        Assert.Contains("TRK-9000", shipped.HtmlBody);
        Assert.Contains("UPS", shipped.HtmlBody);
        Assert.Contains(orderId.ToString()[..8], shipped.HtmlBody);
    }

    [Fact]
    public async Task Out_of_stock_alert_goes_to_operations()
    {
        using var factory = new NotificationApiFactory();

        var sent = await WithManagerAsync(factory, manager =>
            manager.HandleProductOutOfStockAsync(
                new ProductOutOfStock(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    "Trail Runner",
                    DateTimeOffset.UtcNow),
                "evt-stock",
                CancellationToken.None));

        Assert.True(sent);

        var email = Assert.Single(factory.Email.Sent);

        Assert.Equal("ops@ecommerce.test", email.To);
        Assert.Contains("Trail Runner", email.HtmlBody);
    }

    [Fact]
    public async Task Identity_events_remember_the_address_used_for_order_mail()
    {
        using var factory = new NotificationApiFactory();

        await WithManagerAsync(factory, manager =>
            manager.HandleUserRegisteredAsync(
                new UserRegistered(
                    UserId, "remembered@example.com", "Buyer", DateTimeOffset.UtcNow),
                "evt-register-address",
                CancellationToken.None));

        await WithManagerAsync(factory, manager =>
            manager.HandleOrderCancelledAsync(
                new OrderCancelled(
                    Guid.NewGuid(),
                    UserId,
                    "customer_request",
                    DateTimeOffset.UtcNow),
                "evt-cancel-address",
                CancellationToken.None));

        var cancelled = Assert.Single(
            factory.Email.Sent,
            message => message.Subject == "Your order was cancelled");

        Assert.Equal("remembered@example.com", cancelled.To);
    }

    private static async Task SetPromotionsAsync(
        NotificationApiFactory factory,
        bool emailPromotions)
    {
        using var scope = factory.Services.CreateScope();
        var preferences = scope.ServiceProvider
            .GetRequiredService<NotificationPreferencesManager>();

        var result = await preferences.UpdateAsync(
            UserId,
            new NotificationService.Api.Contracts.UpdateNotificationSettingsRequest
            {
                EmailPromotions = emailPromotions
            },
            CancellationToken.None);

        Assert.True(result.Succeeded);
    }

    private static async Task<T> WithManagerAsync<T>(
        NotificationApiFactory factory,
        Func<NotificationManager, Task<T>> action)
    {
        using var scope = factory.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<NotificationManager>();

        return await action(manager);
    }

    private static async Task<T> WithDbAsync<T>(
        NotificationApiFactory factory,
        Func<NotificationDbContext, Task<T>> action)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();

        return await action(db);
    }

    private static Task<NotificationLog?> FindLogAsync(
        NotificationApiFactory factory,
        string eventId) =>
        WithDbAsync(factory, db => db.NotificationLogs
            .AsNoTracking()
            .SingleOrDefaultAsync(log => log.EventId == eventId));
}
