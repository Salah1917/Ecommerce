using System.Net;
using System.Net.Http.Json;
using Ecommerce.ServiceDefaults.Options;
using Microsoft.Extensions.Options;

namespace OrderService.Api.Clients;

public sealed record PaymentInitiation(
    string Status,
    string? PaymentIntentId,
    string? ClientSecret);

public interface IPaymentClient
{
    Task<PaymentInitiation> InitiateAsync(
        Guid orderId,
        decimal amount,
        string currency,
        Guid customerId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Requests a refund. Returns true when the refund was accepted or had already
    /// been fully refunded; false on an unrecoverable conflict.
    /// </summary>
    Task<bool> RefundAsync(
        string paymentIntentId,
        decimal amount,
        string reason,
        CancellationToken cancellationToken);
}

public sealed class PaymentClient : IPaymentClient
{
    private readonly HttpClient _http;

    public PaymentClient(HttpClient http, IOptions<InternalApiOptions> options)
    {
        _http = http;
        InternalApiClient.ApplyApiKeyHeader(_http, options.Value);
    }

    public async Task<PaymentInitiation> InitiateAsync(
        Guid orderId,
        decimal amount,
        string currency,
        Guid customerId,
        CancellationToken cancellationToken)
    {
        var payload = new
        {
            order_id = orderId,
            amount,
            currency,
            customer_id = customerId
        };

        var response = await SendAsync(
            () => _http.PostAsJsonAsync(
                "api/payments/initiate",
                payload,
                InternalApiClient.Json,
                cancellationToken),
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new ServiceUnavailableException(
                $"Payment Service returned {(int)response.StatusCode}.");
        }

        var payment = await response.Content.ReadFromJsonAsync<PaymentInitiation>(
            InternalApiClient.Json, cancellationToken);

        return payment ?? throw new ServiceUnavailableException(
            "Payment Service returned an empty body.");
    }

    public async Task<bool> RefundAsync(
        string paymentIntentId,
        decimal amount,
        string reason,
        CancellationToken cancellationToken)
    {
        var payload = new
        {
            payment_intent_id = paymentIntentId,
            amount,
            reason
        };

        var response = await SendAsync(
            () => _http.PostAsJsonAsync(
                "api/payments/refund",
                payload,
                InternalApiClient.Json,
                cancellationToken),
            cancellationToken);

        return response.IsSuccessStatusCode ||
            response.StatusCode == HttpStatusCode.Conflict;
    }

    private async Task<HttpResponseMessage> SendAsync(
        Func<Task<HttpResponseMessage>> send,
        CancellationToken cancellationToken)
    {
        try
        {
            return await send();
        }
        catch (Exception exception)
            when (exception is HttpRequestException or TaskCanceledException
                && !cancellationToken.IsCancellationRequested)
        {
            throw new ServiceUnavailableException(
                "Payment Service is unreachable.", exception);
        }
    }
}
