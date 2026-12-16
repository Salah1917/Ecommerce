using System.ComponentModel.DataAnnotations;

namespace NotificationService.Api.Contracts;

public sealed class UpdateNotificationSettingsRequest
{
    public bool? EmailOrderUpdates { get; set; }

    public bool? EmailPromotions { get; set; }

    public bool? SmsAlerts { get; set; }
}

public sealed record NotificationSettingsResponse(
    bool EmailOrderUpdates,
    bool EmailPromotions,
    bool SmsAlerts);
