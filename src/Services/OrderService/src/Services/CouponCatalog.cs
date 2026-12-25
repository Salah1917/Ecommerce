namespace OrderService.Api.Services;

public sealed class CouponDefinition
{
    /// <summary>Percentage discount applied to the cart subtotal.</summary>
    public decimal Percent { get; set; }

    public DateTimeOffset? ExpiresAt { get; set; }
}

public sealed record CouponEvaluation(bool IsValid, decimal Discount);

/// <summary>
/// Configuration-backed coupon catalog. Codes live under the <c>Coupons</c>
/// section; unknown or expired codes are rejected with 422 by checkout.
/// </summary>
public sealed class CouponCatalog
{
    private readonly IReadOnlyDictionary<string, CouponDefinition> _coupons;

    public CouponCatalog(IConfiguration configuration)
    {
        _coupons = configuration
            .GetSection("Coupons")
            .Get<Dictionary<string, CouponDefinition>>() ??
            new Dictionary<string, CouponDefinition>();
    }

    public CouponEvaluation Evaluate(string? code, decimal subtotal)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return new CouponEvaluation(true, 0m);
        }

        if (!_coupons.TryGetValue(code.Trim(), out var coupon))
        {
            return new CouponEvaluation(false, 0m);
        }

        if (coupon.ExpiresAt is not null &&
            coupon.ExpiresAt.Value <= DateTimeOffset.UtcNow)
        {
            return new CouponEvaluation(false, 0m);
        }

        var discount = Math.Round(
            subtotal * coupon.Percent / 100m,
            2,
            MidpointRounding.AwayFromZero);

        return new CouponEvaluation(
            true,
            Math.Clamp(discount, 0m, subtotal));
    }
}
