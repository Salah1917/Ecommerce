using Microsoft.EntityFrameworkCore;
using NotificationService.Api.Contracts;
using NotificationService.Api.Data;
using NotificationService.Api.Entities;

namespace NotificationService.Api.Services;

/// <summary>
/// Reads and writes per-user notification preferences. Missing rows resolve to
/// the documented defaults so a user never sees an empty settings page.
/// </summary>
public sealed class NotificationPreferencesManager
{
    private readonly NotificationDbContext _db;

    public NotificationPreferencesManager(NotificationDbContext db)
    {
        _db = db;
    }

    public async Task<NotificationSettingsResponse> GetAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var preference = await _db.NotificationPreferences
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.UserId == userId, cancellationToken);

        return preference is null
            ? new NotificationSettingsResponse(true, true, false)
            : ToResponse(preference);
    }

    /// <summary>
    /// Stores the latest address seen on an identity event so later order events
    /// (which only carry a user id) can be delivered.
    /// </summary>
    public async Task RememberEmailAsync(
        Guid userId,
        string email,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return;
        }

        var preference = await _db.NotificationPreferences
            .SingleOrDefaultAsync(item => item.UserId == userId, cancellationToken);

        if (preference is null)
        {
            preference = new NotificationPreference { UserId = userId };
            _db.NotificationPreferences.Add(preference);
        }

        if (string.Equals(
                preference.RecipientEmail,
                email,
                StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        preference.RecipientEmail = email;
        preference.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<string?> FindEmailAsync(
        Guid userId,
        CancellationToken cancellationToken) =>
        await _db.NotificationPreferences
            .AsNoTracking()
            .Where(item => item.UserId == userId)
            .Select(item => item.RecipientEmail)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<ServiceResult<NotificationSettingsResponse>> UpdateAsync(
        Guid userId,
        UpdateNotificationSettingsRequest request,
        CancellationToken cancellationToken)
    {
        if (request.EmailOrderUpdates == false)
        {
            return ServiceResult<NotificationSettingsResponse>.Validation(
                "Transactional notifications cannot be disabled.");
        }

        var preference = await _db.NotificationPreferences
            .SingleOrDefaultAsync(item => item.UserId == userId, cancellationToken);

        if (preference is null)
        {
            preference = new NotificationPreference { UserId = userId };
            _db.NotificationPreferences.Add(preference);
        }

        // Order/security/payment mail is mandatory; ignore any attempt to disable it.
        preference.EmailOrderUpdates = true;

        if (request.EmailPromotions is { } promotions)
        {
            preference.EmailPromotions = promotions;
        }

        if (request.SmsAlerts is { } sms)
        {
            preference.SmsAlerts = sms;
        }

        preference.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        return ServiceResult<NotificationSettingsResponse>.Ok(
            ToResponse(preference));
    }

    private static NotificationSettingsResponse ToResponse(
        NotificationPreference preference) =>
        new(
            preference.EmailOrderUpdates,
            preference.EmailPromotions,
            preference.SmsAlerts);
}
