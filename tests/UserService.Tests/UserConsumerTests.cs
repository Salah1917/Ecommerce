using Ecommerce.Contracts.Enums;
using Ecommerce.Contracts.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UserService.Api.Data;
using UserService.Api.Entities;
using UserService.Tests.Infrastructure;
using Xunit;

namespace UserService.Tests;

/// <summary>
/// Verifies the MassTransit consumers that keep UserDb in sync with Auth events.
/// </summary>
public sealed class UserConsumerTests
{
    [Fact]
    public async Task Auth_events_create_and_activate_the_local_profile()
    {
        await using var factory = new UserApiFactory();

        _ = new UserTestClient(factory); // starts the host and its bus
        var publisher = factory.Services.GetRequiredService<IPublishEndpoint>();

        var userId = Guid.NewGuid();
        var registeredAt = DateTimeOffset.UtcNow;

        await publisher.Publish(
            new UserRegistered(userId, "New.User@Example.com", "New User", registeredAt));

        await WaitForAsync(
            factory,
            db => db.Users.SingleOrDefaultAsync(user => user.Id == userId));

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<UserDbContext>();
            var profile = await db.Users.SingleAsync(user => user.Id == userId);

            Assert.Equal("new.user@example.com", profile.Email);
            Assert.Equal("New User", profile.FullName);
            Assert.Equal(UserStatus.Pending, profile.Status);
        }

        await publisher.Publish(
            new UserStatusChanged(userId, UserStatus.Active, DateTimeOffset.UtcNow));

        await WaitForAsync(
            factory,
            db => db.Users.SingleOrDefaultAsync(
                user => user.Id == userId && user.Status == UserStatus.Active));

        // A duplicate registration event must not reset the profile or throw.
        await publisher.Publish(
            new UserRegistered(userId, "new.user@example.com", "New User", registeredAt));

        await Task.Delay(500);

        await using var verifyScope = factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<UserDbContext>();

        Assert.Equal(1, await verifyDb.Users.CountAsync(user => user.Id == userId));
        Assert.Equal(
            UserStatus.Active,
            (await verifyDb.Users.SingleAsync(user => user.Id == userId)).Status);
    }

    private static async Task WaitForAsync(
        UserApiFactory factory,
        Func<UserDbContext, Task<UserProfile?>> query)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);

        while (DateTime.UtcNow < deadline)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<UserDbContext>();

            if (await query(db) is not null)
            {
                return;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException("The consumer did not process the event in time.");
    }
}
