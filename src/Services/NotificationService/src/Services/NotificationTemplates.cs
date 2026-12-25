using System.Globalization;
using System.Net;
using Ecommerce.Contracts.Events;

namespace NotificationService.Api.Services;

public sealed record NotificationContent(string Subject, string Html, string Text);

/// <summary>
/// Inline, dependency-free HTML emails. Every template shares the same shell so
/// transactional and promotional mail look consistent.
/// </summary>
public static class NotificationTemplates
{
    private const string Brand = "Ecommerce";

    public static NotificationContent Welcome(UserRegistered message) =>
        Build(
            "Welcome aboard",
            "Your account is ready",
            $"""
             <p>Hi {Encode(message.FullName)},</p>
             <p>Thanks for creating your {Brand} account. Confirm your email with the
             one-time code we sent separately, then you can start shopping.</p>
             <p>If you did not create this account, you can ignore this message.</p>
             """,
            $"""
             Hi {message.FullName},

             Thanks for creating your {Brand} account. Confirm your email with the
             one-time code we sent separately.
             """);

    public static NotificationContent Otp(OtpRequested message) =>
        Build(
            "Your verification code",
            "Verify your email address",
            $"""
             <p>Use the following code to complete your {Encode(message.Purpose.Replace('_', ' '))}:</p>
             <p style="font-size:28px;font-weight:700;letter-spacing:6px;margin:24px 0;">
               {Encode(message.OtpCode)}
             </p>
             <p>The code expires at {Format(message.ExpiresAt)}. If you did not request it,
             no action is required.</p>
             """,
            $"""
             Your verification code is {message.OtpCode}.
             It expires at {Format(message.ExpiresAt)}.
             """);

    public static NotificationContent PasswordReset(PasswordResetRequested message) =>
        Build(
            "Reset your password",
            "Password reset requested",
            $"""
             <p>We received a request to reset the password for {Encode(message.Email)}.</p>
             <p>Use this reset token in the app:</p>
             <p style="font-size:18px;font-weight:700;letter-spacing:2px;margin:24px 0;">
               {Encode(message.ResetToken)}
             </p>
             <p>The token expires at {Format(message.ExpiresAt)}. If you did not request a
             reset, you can safely ignore this email.</p>
             """,
            $"""
             Reset token: {message.ResetToken}
             Expires at: {Format(message.ExpiresAt)}
             """);

    public static NotificationContent OrderPaid(OrderPaid message) =>
        Build(
            "Payment received",
            "We are preparing your order",
            $"""
             <p>Thanks! We received your payment for order
             <strong>{Encode(ShortId(message.OrderId))}</strong>.</p>
             <table style="width:100%;border-collapse:collapse;margin:20px 0;">
               <tr>
                 <td style="padding:8px 0;color:#64748b;">Total paid</td>
                 <td style="padding:8px 0;text-align:right;font-weight:700;">
                   {Encode(Money(message.Total))}
                 </td>
               </tr>
             </table>
             <p>You will get another email as soon as your parcel ships.</p>
             """,
            $"""
             Payment received for order {ShortId(message.OrderId)}.
             Total paid: {Money(message.Total)}.
             """);

    public static NotificationContent OrderShipped(OrderShipped message) =>
        Build(
            "Your order is on the way",
            $"Order {ShortId(message.OrderId)} has shipped",
            $"""
             <p>Good news, your order <strong>{Encode(ShortId(message.OrderId))}</strong>
             left our warehouse.</p>
             <table style="width:100%;border-collapse:collapse;margin:20px 0;">
               <tr>
                 <td style="padding:8px 0;color:#64748b;">Carrier</td>
                 <td style="padding:8px 0;text-align:right;font-weight:700;">
                   {Encode(message.Carrier)}
                 </td>
               </tr>
               <tr>
                 <td style="padding:8px 0;color:#64748b;">Tracking number</td>
                 <td style="padding:8px 0;text-align:right;font-weight:700;">
                   {Encode(message.TrackingNumber)}
                 </td>
               </tr>
             </table>
             <p>Use the tracking number on the carrier site to follow your delivery.</p>
             """,
            $"""
             Order {ShortId(message.OrderId)} has shipped.
             Carrier: {message.Carrier}
             Tracking number: {message.TrackingNumber}
             """);

    public static NotificationContent OrderCancelled(OrderCancelled message) =>
        Build(
            "Your order was cancelled",
            $"Order {ShortId(message.OrderId)} was cancelled",
            $"""
             <p>Order <strong>{Encode(ShortId(message.OrderId))}</strong> has been cancelled.</p>
             <p>Reason: {Encode(message.Reason)}</p>
             <p>If a payment was captured, the refund is processed automatically. It can
             take a few business days to appear on your statement.</p>
             """,
            $"""
             Order {ShortId(message.OrderId)} was cancelled.
             Reason: {message.Reason}
             """);

    public static NotificationContent PaymentFailed(PaymentFailed message) =>
        Build(
            "Payment could not be completed",
            "Action needed for your order",
            $"""
             <p>We could not complete the payment for order
             <strong>{Encode(ShortId(message.OrderId))}</strong>.</p>
             <p>Reason from the payment provider: {Encode(message.Reason)}</p>
             <p>Open your orders page and try again with another payment method. Your
             items are held for a short time.</p>
             """,
            $"""
             Payment for order {ShortId(message.OrderId)} failed.
             Reason: {message.Reason}
             """);

    public static NotificationContent OutOfStock(ProductOutOfStock message) =>
        Build(
            "Product out of stock",
            $"{message.ProductName} is out of stock",
            $"""
             <p><strong>{Encode(message.ProductName)}</strong> just reached zero stock.</p>
             <table style="width:100%;border-collapse:collapse;margin:20px 0;">
               <tr>
                 <td style="padding:8px 0;color:#64748b;">Product id</td>
                 <td style="padding:8px 0;text-align:right;">{Encode(message.ProductId.ToString())}</td>
               </tr>
               <tr>
                 <td style="padding:8px 0;color:#64748b;">Variant id</td>
                 <td style="padding:8px 0;text-align:right;">{Encode(message.VariantId.ToString())}</td>
               </tr>
               <tr>
                 <td style="padding:8px 0;color:#64748b;">Detected</td>
                 <td style="padding:8px 0;text-align:right;">{Format(message.OccurredAt)}</td>
               </tr>
             </table>
             <p>Review the catalog listing and restock or hide the variant.</p>
             """,
            $"""
             {message.ProductName} is out of stock (variant {message.VariantId}).
             Detected at {Format(message.OccurredAt)}.
             """);

    private static NotificationContent Build(
        string subject,
        string heading,
        string bodyHtml,
        string textBody)
    {
        var html = $"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width, initial-scale=1" />
              <title>{Encode(subject)}</title>
            </head>
            <body style="margin:0;padding:0;background:#f1f5f9;font-family:-apple-system,Segoe UI,Roboto,Arial,sans-serif;color:#0f172a;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f1f5f9;padding:32px 12px;">
                <tr>
                  <td align="center">
                    <table role="presentation" width="600" cellpadding="0" cellspacing="0" style="max-width:600px;background:#ffffff;border-radius:12px;overflow:hidden;box-shadow:0 8px 24px rgba(15,23,42,.08);">
                      <tr>
                        <td style="background:#0f172a;color:#ffffff;padding:20px 28px;font-size:18px;font-weight:700;">
                          {Brand}
                        </td>
                      </tr>
                      <tr>
                        <td style="padding:28px;">
                          <h1 style="margin:0 0 16px;font-size:22px;line-height:1.3;">{Encode(heading)}</h1>
                          <div style="font-size:15px;line-height:1.6;color:#334155;">
                            {bodyHtml}
                          </div>
                        </td>
                      </tr>
                      <tr>
                        <td style="padding:18px 28px;background:#f8fafc;color:#94a3b8;font-size:12px;">
                          This message was sent by {Brand}. Transactional messages
                          cannot be disabled.
                        </td>
                      </tr>
                    </table>
                  </td>
                </tr>
              </table>
            </body>
            </html>
            """;

        return new NotificationContent(subject, html, textBody);
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);

    private static string Format(DateTimeOffset value) =>
        value.ToUniversalTime().ToString("u", CultureInfo.InvariantCulture);

    private static string Money(decimal value) =>
        value.ToString("0.00", CultureInfo.InvariantCulture);

    private static string ShortId(Guid id) => id.ToString()[..8];
}
