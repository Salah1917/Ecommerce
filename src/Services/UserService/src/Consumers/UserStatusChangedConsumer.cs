using Ecommerce.Contracts.Events;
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

    public UserStatusChangedConsumer(UserDbContext db, IProfileCache cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task Consume(ConsumeContext<UserStatusChanged> context)
    {
        var message = context.Message;
        var profile = await _db.Users
            .SingleOrDefaultAsync(user => user.Id == message.UserId);

        if (profile is null)
        {
            return;
        }

        profile.Status = message.Status;
        profile.UpdatedAt = message.ChangedAt;

        await _db.SaveChangesAsync();
        await _cache.RemoveAsync(message.UserId, CancellationToken.None);
    }
}
