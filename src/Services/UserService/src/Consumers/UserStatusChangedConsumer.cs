using Ecommerce.Contracts.Events;
using Ecommerce.ServiceDefaults.Observability;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using UserService.Api.Data;
using UserService.Api.Services;

namespace UserService.Api.Consumers;

/// <summary>
/// Keeps the local profile status in sync with the Auth Service.
/// </summary>
public sealed class UserStatusChangedConsumer : IConsumer<UserStatusChanged>
{
    private readonly UserDbContext _db;
    private readonly IProfileCache _cache;
    private readonly ILogger<UserStatusChangedConsumer> _logger;

    public UserStatusChangedConsumer(
        UserDbContext db,
        IProfileCache cache,
        ILogger<UserStatusChangedConsumer> logger)
    {
        _db = db;
        _cache = cache;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<UserStatusChanged> context)
    {
        using var scope = context.BeginConsumerScope(_logger);

        var message = context.Message;
        var profile = await _db.Users
            .SingleOrDefaultAsync(user => user.Id == message.UserId);

        if (profile is null)
        {
            _logger.LogWarning(
                "Consumed {EventType} for unknown user {UserId}; ignoring",
                nameof(UserStatusChanged),
                message.UserId);

            return;
        }

        var fromStatus = profile.Status;

        profile.Status = message.Status;
        profile.UpdatedAt = message.ChangedAt;

        await _db.SaveChangesAsync();
        await _cache.RemoveAsync(message.UserId, CancellationToken.None);

        _logger.LogInformation(
            "Consumed {EventType}; user {UserId} status {FromStatus} -> {ToStatus}",
            nameof(UserStatusChanged),
            message.UserId,
            fromStatus,
            message.Status);
    }
}
