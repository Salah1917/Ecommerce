using CartService.Api.Services;
using Ecommerce.Contracts.Events;
using Ecommerce.ServiceDefaults.Observability;
using MassTransit;

namespace CartService.Api.Consumers;

/// <summary>
/// Drops Redis cart state once the Order Service has accepted an order.
/// </summary>
public sealed class CartClearedConsumer : IConsumer<CartCleared>
{
    private readonly CartManager _cart;
    private readonly ILogger<CartClearedConsumer> _logger;

    public CartClearedConsumer(CartManager cart, ILogger<CartClearedConsumer> logger)
    {
        _cart = cart;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<CartCleared> context)
    {
        using var scope = context.BeginConsumerScope(_logger);

        await _cart.ClearForEventAsync(context.Message.UserId, context.CancellationToken);

        _logger.LogInformation(
            "Consumed {EventType} for user {UserId} (order {OrderId})",
            nameof(CartCleared),
            context.Message.UserId,
            context.Message.OrderId);
    }
}
