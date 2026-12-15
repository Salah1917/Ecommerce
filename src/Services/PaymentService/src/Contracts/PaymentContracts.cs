using System.ComponentModel.DataAnnotations;

namespace PaymentService.Api.Contracts;

public sealed class InitiatePaymentRequest
{
    [Required]
    public Guid? OrderId { get; set; }

    [Range(0, 1_000_000, ErrorMessage = "amount must be zero or greater.")]
    public decimal Amount { get; set; }

    [Required]
    [StringLength(3, MinimumLength = 3)]
    public string Currency { get; set; } = "USD";

    public Guid? CustomerId { get; set; }

    /// <summary>Stripe payment method reference; card data never reaches this service.</summary>
    [StringLength(120)]
    public string? PaymentMethodId { get; set; }
}

public sealed class RefundPaymentRequest
{
    [Required]
    [StringLength(120)]
    public string? PaymentIntentId { get; set; }

    /// <summary>Omit to refund the remaining balance in full.</summary>
    [Range(0.01, 1_000_000, ErrorMessage = "amount must be greater than zero.")]
    public decimal? Amount { get; set; }

    [StringLength(300)]
    public string? Reason { get; set; }
}

public sealed record InitiatePaymentResponse(
    Guid PaymentId,
    string Status,
    string? PaymentIntentId,
    string? ClientSecret,
    decimal Amount,
    string Currency,
    string? Last4);

public sealed record RefundPaymentResponse(
    Guid RefundId,
    string Status,
    decimal Amount,
    string Currency);

public sealed record WebhookResponse(string Status);
