using CartService.Api.Services;
using Ecommerce.Contracts.Events;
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
        await _cart.ClearForEventAsync(context.Message.UserId, context.CancellationToken);

        _logger.LogInformation(
            "Consumed CartCleared for user {UserId} (order {OrderId})",
            context.Message.UserId,
            context.Message.OrderId);
    }
}
