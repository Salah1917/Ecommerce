using System.Text.Json;
using Ecommerce.Contracts.Enums;
using Ecommerce.Contracts.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using UserService.Api.Contracts;
using UserService.Api.Data;
using UserService.Api.Entities;

namespace UserService.Api.Services;

/// <summary>
/// Profile, address, and admin operations for the User Service.
/// </summary>
public sealed class UserManager
{
    public const int MaxAddressesPerUser = 5;

    private readonly UserDbContext _db;
    private readonly IProfileCache _cache;
    private readonly IAuthTokenRevoker _authTokenRevoker;
    private readonly IPublishEndpoint _publisher;
    private readonly ILogger<UserManager> _logger;

    public UserManager(
        UserDbContext db,
        IProfileCache cache,
        IAuthTokenRevoker authTokenRevoker,
        IPublishEndpoint publisher,
        ILogger<UserManager> logger)
    {
        _db = db;
        _cache = cache;
        _authTokenRevoker = authTokenRevoker;
        _publisher = publisher;
        _logger = logger;
    }

    /// <summary>
    /// Returns the cached profile, or loads/creates it from the JWT claims when a
    /// <c>UserRegistered</c> event has not been processed yet.
    /// </summary>
    public async Task<ProfileResponse> GetOrCreateProfileAsync(
        Guid userId,
        string? email,
        string? fullName,
        string? role,
        CancellationToken cancellationToken)
    {
        var cached = await _cache.GetAsync(userId, cancellationToken);

        if (cached is not null)
        {
            return cached;
        }

        var profile = await LoadProfileAsync(userId, cancellationToken);

        if (profile is null)
        {
            var now = DateTimeOffset.UtcNow;
            profile = new UserProfile
            {
                Id = userId,
                Email = NormalizeEmail(email),
                FullName = fullName ?? string.Empty,
                Role = string.IsNullOrWhiteSpace(role) ? "customer" : role,
                Status = UserStatus.Active,
                CreatedAt = now,
                UpdatedAt = now
            };

            _db.Users.Add(profile);

            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Another request created the profile first.
                _db.Entry(profile).State = EntityState.Detached;

                profile = await LoadProfileAsync(userId, cancellationToken)
                    ?? throw new InvalidOperationException(
                        $"Profile {userId} disappeared after a concurrency conflict.");
            }
        }

        var response = ToProfileResponse(profile);
        await _cache.SetAsync(userId, response, cancellationToken);

        return response;
    }

    public async Task<ServiceResult<ProfileResponse>> UpdateProfileAsync(
        Guid userId,
        UpdateProfileRequest request,
        CancellationToken cancellationToken)
    {
        var profile = await GetOrCreateEntityAsync(userId, cancellationToken);
        var now = DateTimeOffset.UtcNow;

        if (request.FullName is not null)
        {
            profile.FullName = request.FullName.Trim();
        }

        if (request.Phone is not null)
        {
            profile.Phone = string.IsNullOrWhiteSpace(request.Phone)
                ? null
                : request.Phone.Trim();
        }

        if (request.AvatarUrl is not null)
        {
            profile.AvatarUrl = string.IsNullOrWhiteSpace(request.AvatarUrl)
                ? null
                : request.AvatarUrl.Trim();
        }

        profile.UpdatedAt = now;

        await _db.SaveChangesAsync(cancellationToken);
        await _cache.RemoveAsync(userId, cancellationToken);

        return ServiceResult<ProfileResponse>.Ok(ToProfileResponse(profile));
    }

    public async Task<ServiceResult<AddressResponse>> CreateAddressAsync(
        Guid userId,
        AddressRequest request,
        CancellationToken cancellationToken)
    {
        await GetOrCreateEntityAsync(userId, cancellationToken);

        var addressCount = await _db.Addresses.CountAsync(
            address => address.UserId == userId, cancellationToken);

        if (addressCount >= MaxAddressesPerUser)
        {
            return ServiceResult<AddressResponse>.Fail(
                409, $"A user may save at most {MaxAddressesPerUser} addresses.");
        }

        var now = DateTimeOffset.UtcNow;

        await using var transaction = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        if (request.IsDefault)
        {
            await ClearDefaultAsync(userId, exceptAddressId: null, cancellationToken);
        }

        var address = new Address
        {
            UserId = userId,
            Label = request.Label.Trim(),
            Street = request.Street.Trim(),
            City = request.City.Trim(),
            State = request.State.Trim(),
            Zip = request.Zip.Trim(),
            Country = request.Country.Trim(),
            IsDefault = request.IsDefault,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Addresses.Add(address);
        await _db.SaveChangesAsync(cancellationToken);

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        await _cache.RemoveAsync(userId, cancellationToken);

        return ServiceResult<AddressResponse>.Created(ToAddressResponse(address));
    }

    public async Task<ServiceResult<AddressResponse>> UpdateAddressAsync(
        Guid userId,
        Guid addressId,
        AddressRequest request,
        CancellationToken cancellationToken)
    {
        var address = await _db.Addresses
            .SingleOrDefaultAsync(a => a.Id == addressId, cancellationToken);

        if (address is null)
        {
            return ServiceResult<AddressResponse>.Fail(404, "Address not found.");
        }

        if (address.UserId != userId)
        {
            return ServiceResult<AddressResponse>.Fail(403, "Address does not belong to this user.");
        }

        await using var transaction = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        if (request.IsDefault)
        {
            await ClearDefaultAsync(userId, addressId, cancellationToken);
        }

        address.Label = request.Label.Trim();
        address.Street = request.Street.Trim();
        address.City = request.City.Trim();
        address.State = request.State.Trim();
        address.Zip = request.Zip.Trim();
        address.Country = request.Country.Trim();
        address.IsDefault = request.IsDefault;
        address.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        await _cache.RemoveAsync(userId, cancellationToken);

        return ServiceResult<AddressResponse>.Ok(ToAddressResponse(address));
    }

    public async Task<ServiceResult<MessageResponse>> DeleteAddressAsync(
        Guid userId,
        Guid addressId,
        CancellationToken cancellationToken)
    {
        var address = await _db.Addresses
            .SingleOrDefaultAsync(a => a.Id == addressId, cancellationToken);

        if (address is null)
        {
            return ServiceResult<MessageResponse>.Fail(404, "Address not found.");
        }

        if (address.UserId != userId)
        {
            return ServiceResult<MessageResponse>.Fail(403, "Address does not belong to this user.");
        }

        if (address.IsDefault)
        {
            return ServiceResult<MessageResponse>.Fail(
                409, "Cannot delete the default address. Set another default first.");
        }

        _db.Addresses.Remove(address);
        await _db.SaveChangesAsync(cancellationToken);
        await _cache.RemoveAsync(userId, cancellationToken);

        return ServiceResult<MessageResponse>.Ok(new MessageResponse("Address deleted"));
    }

    public async Task<PagedUsersResponse> ListUsersAsync(
        string? role,
        UserStatus? status,
        string? search,
        int page,
        int perPage,
        CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        perPage = Math.Clamp(perPage, 1, 100);

        var query = _db.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(role))
        {
            var normalizedRole = role.Trim().ToLowerInvariant();
            query = query.Where(user => user.Role == normalizedRole);
        }

        if (status is not null)
        {
            query = query.Where(user => user.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(user =>
                user.Email.Contains(term) || user.FullName.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(user => user.CreatedAt)
            .Skip((page - 1) * perPage)
            .Take(perPage)
            .Select(user => new AdminUserResponse(
                user.Id,
                user.Email,
                user.FullName,
                user.Role,
                FormatStatus(user.Status),
                user.Phone,
                user.AvatarUrl,
                user.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedUsersResponse(items, total, page, perPage);
    }

    public async Task<ServiceResult<AdminUserResponse>> UpdateStatusAsync(
        Guid targetUserId,
        Guid actorId,
        UserStatus status,
        CancellationToken cancellationToken)
    {
        var profile = await _db.Users
            .SingleOrDefaultAsync(user => user.Id == targetUserId, cancellationToken);

        if (profile is null)
        {
            return ServiceResult<AdminUserResponse>.Fail(404, "User not found.");
        }

        var previousStatus = profile.Status;

        if (status is UserStatus.Suspended or UserStatus.Banned)
        {
            try
            {
                await _authTokenRevoker.RevokeAllAsync(targetUserId, cancellationToken);
            }
            catch (HttpRequestException exception)
            {
                _logger.LogError(
                    exception, "Could not revoke sessions for user {UserId}", targetUserId);

                return ServiceResult<AdminUserResponse>.Fail(
                    502, "Unable to revoke the user's sessions. Status was not changed.");
            }
        }

        var now = DateTimeOffset.UtcNow;

        profile.Status = status;
        profile.UpdatedAt = now;

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = targetUserId,
            ActorId = actorId,
            Action = "user.status_changed",
            Details = JsonSerializer.Serialize(new
            {
                from = FormatStatus(previousStatus),
                to = FormatStatus(status)
            }),
            CreatedAt = now
        });

        if (previousStatus != status)
        {
            await _publisher.Publish(
                new UserStatusChanged(targetUserId, status, now),
                cancellationToken);
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _cache.RemoveAsync(targetUserId, cancellationToken);

        _logger.LogInformation(
            "Admin {ActorId} changed status for {UserId} from {From} to {To}",
            actorId,
            targetUserId,
            FormatStatus(previousStatus),
            FormatStatus(status));

        return ServiceResult<AdminUserResponse>.Ok(new AdminUserResponse(
            profile.Id,
            profile.Email,
            profile.FullName,
            profile.Role,
            FormatStatus(profile.Status),
            profile.Phone,
            profile.AvatarUrl,
            profile.CreatedAt));
    }

    public async Task<AddressResponse?> GetAddressAsync(
        Guid userId,
        Guid addressId,
        CancellationToken cancellationToken)
    {
        var address = await _db.Addresses
            .AsNoTracking()
            .SingleOrDefaultAsync(
                a => a.Id == addressId && a.UserId == userId,
                cancellationToken);

        return address is null ? null : ToAddressResponse(address);
    }

    private async Task<UserProfile> GetOrCreateEntityAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var profile = await _db.Users
            .Include(user => user.Addresses)
            .SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);

        if (profile is not null)
        {
            return profile;
        }

        var now = DateTimeOffset.UtcNow;
        profile = new UserProfile
        {
            Id = userId,
            Email = $"user-{userId:N}@unknown.local",
            FullName = string.Empty,
            Role = "customer",
            Status = UserStatus.Active,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Users.Add(profile);
        await _db.SaveChangesAsync(cancellationToken);

        return profile;
    }

    private async Task<UserProfile?> LoadProfileAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        return await _db.Users
            .Include(user => user.Addresses)
            .SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);
    }

    private async Task ClearDefaultAsync(
        Guid userId,
        Guid? exceptAddressId,
        CancellationToken cancellationToken)
    {
        var defaults = await _db.Addresses
            .Where(address => address.UserId == userId && address.IsDefault)
            .ToListAsync(cancellationToken);

        foreach (var address in defaults)
        {
            if (address.Id != exceptAddressId)
            {
                address.IsDefault = false;
                address.UpdatedAt = DateTimeOffset.UtcNow;
            }
        }
    }

    private static ProfileResponse ToProfileResponse(UserProfile profile) =>
        new(
            profile.Id,
            profile.Email,
            profile.FullName,
            profile.Role,
            FormatStatus(profile.Status),
            profile.Phone,
            profile.AvatarUrl,
            profile.Addresses
                .OrderByDescending(address => address.IsDefault)
                .ThenBy(address => address.CreatedAt)
                .Select(ToAddressResponse)
                .ToList(),
            profile.CreatedAt);

    private static AddressResponse ToAddressResponse(Address address) =>
        new(
            address.Id,
            address.Label,
            address.Street,
            address.City,
            address.State,
            address.Zip,
            address.Country,
            address.IsDefault,
            address.CreatedAt,
            address.UpdatedAt);

    private static string FormatStatus(UserStatus status) =>
        status.ToString().ToLowerInvariant();

    private static string NormalizeEmail(string? email) =>
        string.IsNullOrWhiteSpace(email)
            ? "unknown@example.com"
            : email.Trim().ToLowerInvariant();
}
