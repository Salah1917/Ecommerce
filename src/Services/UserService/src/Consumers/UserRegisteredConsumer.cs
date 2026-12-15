using Ecommerce.Contracts.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using UserService.Api.Data;
using UserService.Api.Entities;
using UserService.Api.Services;

namespace UserService.Api.Consumers;

/// <summary>
/// Creates the local profile when the Auth Service reports a new identity.
/// </summary>
public sealed class UserRegisteredConsumer : IConsumer<UserRegistered>
{
    private readonly UserDbContext _db;
    private readonly IProfileCache _cache;
    private readonly ILogger<UserRegisteredConsumer> _logger;

    public UserRegisteredConsumer(
        UserDbContext db,
        IProfileCache cache,
        ILogger<UserRegisteredConsumer> logger)
    {
        _db = db;
        _cache = cache;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<UserRegistered> context)
    {
        var message = context.Message;

        if (await _db.Users.AnyAsync(user => user.Id == message.UserId))
        {
            return;
        }

        var email = message.Email.Trim().ToLowerInvariant();

        _db.Users.Add(new UserProfile
        {
            Id = message.UserId,
            Email = email,
            FullName = message.FullName,
            Role = "customer",
            Status = Ecommerce.Contracts.Enums.UserStatus.Pending,
            CreatedAt = message.RegisteredAt,
            UpdatedAt = message.RegisteredAt
        });

        try
        {
            await _db.SaveChangesAsync();
            await _cache.RemoveAsync(message.UserId, CancellationToken.None);
        }
        catch (DbUpdateException)
        {
            _logger.LogDebug(
                "Profile for {UserId} already exists; ignoring duplicate event",
                message.UserId);
        }
    }
}
