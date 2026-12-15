using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ecommerce.Contracts.Enums;
using Ecommerce.Contracts.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using OrderService.Api.Clients;
using OrderService.Api.Contracts;
using OrderService.Api.Data;
using OrderService.Api.Entities;

namespace OrderService.Api.Services;

/// <summary>
/// Outcome of checkout: a 201 response, a structured stock conflict, or a
/// ProblemDetails-style failure.
/// </summary>
public sealed record OrderCreateResult(
    int StatusCode,
    CreateOrderResponse? Value,
    string? Error,
    IReadOnlyList<UnavailableItemResponse>? UnavailableItems)
{
    public bool Succeeded => StatusCode is >= 200 and < 300;
}

/// <summary>
/// Order use cases: checkout, history/detail reads, admin lifecycle transitions,
/// payment confirmation/compensation, and abandoned-checkout expiry.
/// </summary>
public sealed class OrderManager
{
    private static readonly JsonSerializerOptions StoredJson = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    private readonly OrderDbContext _db;
    private readonly IPublishEndpoint _publisher;
    private readonly ICartClient _cart;
    private readonly IAddressClient _addresses;
    private readonly IProductClient _products;
    private readonly IPaymentClient _payments;
    private readonly CouponCatalog _coupons;
    private readonly IConfiguration _configuration;
    private readonly ILogger<OrderManager> _logger;

    public OrderManager(
        OrderDbContext db,
        IPublishEndpoint publisher,
        ICartClient cart,
        IAddressClient addresses,
        IProductClient products,
        IPaymentClient payments,
        CouponCatalog coupons,
        IConfiguration configuration,
        ILogger<OrderManager> logger)
    {
        _db = db;
        _publisher = publisher;
        _cart = cart;
        _addresses = addresses;
        _products = products;
        _payments = payments;
        _coupons = coupons;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<OrderCreateResult> CreateAsync(
        Guid userId,
        CreateOrderRequest request,
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var key = string.IsNullOrWhiteSpace(idempotencyKey)
            ? request.IdempotencyKey?.Trim()
            : idempotencyKey.Trim();

        var requestHash = HashRequest(request);

        if (!string.IsNullOrEmpty(key))
        {
            var replay = await FindIdempotentAsync(
                userId, key, requestHash, cancellationToken);

            if (replay is not null)
            {
                return replay;
            }
        }

        CartSnapshot cart;

        try
        {
            cart = await _cart.GetAsync(userId, cancellationToken);
        }
        catch (ServiceUnavailableException exception)
        {
            _logger.LogWarning(
                exception,
                "Cart lookup failed during checkout for user {UserId}",
                userId);
            return Failure(503, "Cart service is unavailable. Please retry.");
        }

        if (cart.Items.Count == 0)
        {
            return Failure(400, "Cart is empty");
        }

        AddressSnapshot? address;

        try
        {
            address = await _addresses.GetAsync(
                userId, request.AddressId!.Value, cancellationToken);
        }
        catch (ServiceUnavailableException exception)
        {
            _logger.LogWarning(
                exception,
                "Address lookup failed during checkout for user {UserId}",
                userId);
            return Failure(503, "User service is unavailable. Please retry.");
        }

        if (address is null)
        {
            return Failure(422, "Address not found.");
        }

        var coupon = _coupons.Evaluate(request.CouponCode, cart.Total);

        if (!coupon.IsValid)
        {
            return Failure(422, "Coupon invalid or expired");
        }

        IReadOnlyDictionary<Guid, VariantSnapshot> variants;

        try
        {
            variants = await _products.GetVariantsAsync(
                cart.Items.Select(item => item.VariantId).ToList(),
                cancellationToken);
        }
        catch (ServiceUnavailableException exception)
        {
            _logger.LogWarning(
                exception,
                "Product lookup failed during checkout for user {UserId}",
                userId);
            return Failure(503, "Product service is unavailable. Please retry.");
        }

        var orderId = Guid.NewGuid();

        StockReservationOutcome reservation;

        try
        {
            reservation = await _products.ReserveAsync(
                orderId,
                cart.Items
                    .Select(item => (item.VariantId, item.Quantity))
                    .ToList(),
                cancellationToken);
        }
        catch (ServiceUnavailableException exception)
        {
            _logger.LogWarning(
                exception,
                "Stock reservation failed during checkout for user {UserId} (order {OrderId})",
                userId,
                orderId);
            return Failure(503, "Product service is unavailable. Please retry.");
        }

        if (!reservation.Succeeded)
        {
            _logger.LogWarning(
                "Insufficient stock for checkout by user {UserId}: {UnavailableCount} item(s) unavailable",
                userId,
                reservation.UnavailableItems.Count);

            return new OrderCreateResult(
                409,
                null,
                "Insufficient stock.",
                reservation.UnavailableItems
                    .Select(item => new UnavailableItemResponse(
                        item.VariantId,
                        item.RequestedQuantity,
                        item.AvailableQuantity))
                    .ToList());
        }

        var now = DateTimeOffset.UtcNow;
        var subtotal = Math.Round(cart.Total, 2, MidpointRounding.AwayFromZero);
        var discount = coupon.Discount;
        var total = Math.Round(subtotal - discount, 2, MidpointRounding.AwayFromZero);

        var order = BuildOrder(
            orderId,
            userId,
            request,
            address,
            cart,
            variants,
            reservation.ReservationId,
            subtotal,
            discount,
            total,
            now);

        var saga = new OrderSagaState
        {
            OrderId = orderId,
            State = OrderSagaStatus.AwaitingPayment,
            ExpiresAt = now.AddMinutes(
                _configuration.GetValue("Orders:PaymentTimeoutMinutes", 15)),
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Orders.Add(order);
        _db.SagaStates.Add(saga);
        await _db.SaveChangesAsync(cancellationToken);

        PaymentInitiation? payment;

        try
        {
            payment = await _payments.InitiateAsync(
                orderId, total, order.Currency, userId, cancellationToken);
        }
        catch (ServiceUnavailableException exception)
        {
            _logger.LogWarning(
                exception,
                "Payment initiation failed for order {OrderId}; compensating",
                orderId);
            payment = null;
        }

        if (payment is null)
        {
            await ReleaseAsync(order, "payment_service_unavailable", cancellationToken);

            Transition(order, OrderStatus.Cancelled, null, "payment_service_unavailable", now);
            order.CancelReason = "Payment service unavailable";
            order.CancelledAt = now;
            order.UpdatedAt = now;

            saga.State = OrderSagaStatus.Failed;
            saga.FailureReason = "payment_service_unavailable";
            saga.UpdatedAt = now;

            await _db.SaveChangesAsync(cancellationToken);

            return Failure(503, "Payment service is unavailable. Please retry.");
        }

        order.PaymentIntentId = payment.PaymentIntentId;

        var isFree = string.Equals(
            payment.Status, "free", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(
                payment.Status, "succeeded", StringComparison.OrdinalIgnoreCase);

        if (isFree)
        {
            await CommitStockAsync(order, cancellationToken);

            Transition(order, OrderStatus.Paid, null, "free_order", now);
            order.PaidAt = now;
            order.UpdatedAt = now;

            saga.State = OrderSagaStatus.Completed;
            saga.CompletedAt = now;
            saga.UpdatedAt = now;
        }

        var response = new CreateOrderResponse(
            order.Id,
            ToSnake(order.Status),
            order.Total,
            payment.Status,
            payment.PaymentIntentId,
            payment.ClientSecret);

        await _publisher.Publish(
            new OrderCreated(
                order.Id,
                order.UserId,
                order.Total,
                ToItemContracts(order),
                now),
            cancellationToken);

        await _publisher.Publish(
            new CartCleared(userId, order.Id, now),
            cancellationToken);

        if (isFree)
        {
            await _publisher.Publish(
                new OrderPaid(
                    order.Id,
                    order.UserId,
                    order.Total,
                    payment.PaymentIntentId ?? string.Empty,
                    now),
                cancellationToken);
        }

        if (!string.IsNullOrEmpty(key))
        {
            _db.IdempotencyRecords.Add(new IdempotencyRecord
            {
                UserId = userId,
                Key = key,
                RequestHash = requestHash,
                OrderId = order.Id,
                ResponseJson = JsonSerializer.Serialize(response, StoredJson),
                CreatedAt = now
            });
        }

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (!string.IsNullOrEmpty(key))
        {
            // A concurrent request won the unique (user_id, key) race.
            _db.ChangeTracker.Clear();

            var replay = await FindIdempotentAsync(
                userId, key, requestHash, cancellationToken);

            if (replay is not null)
            {
                return replay;
            }

            throw;
        }

        _logger.LogInformation(
            "Created order {OrderId} for user {UserId} with {ItemCount} items (total {Total})",
            order.Id,
            userId,
            order.Items.Count,
            order.Total);

        return new OrderCreateResult(201, response, null, null);
    }

    public async Task<ServiceResult<PagedOrdersResponse>> GetHistoryAsync(
        Guid userId,
        OrderStatus? status,
        int page,
        int perPage,
        CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        perPage = Math.Clamp(perPage, 1, 100);

        var query = _db.Orders
            .AsNoTracking()
            .Where(order => order.UserId == userId);

        if (status is not null)
        {
            query = query.Where(order => order.Status == status);
        }

        var total = await query.CountAsync(cancellationToken);

        var rows = await query
            .OrderByDescending(order => order.CreatedAt)
            .ThenByDescending(order => order.Id)
            .Skip((page - 1) * perPage)
            .Take(perPage)
            .Select(order => new
            {
                order.Id,
                order.Status,
                order.Total,
                ItemCount = order.Items.Count,
                order.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return ServiceResult<PagedOrdersResponse>.Ok(new PagedOrdersResponse(
            rows.Select(row => new OrderListItemResponse(
                row.Id,
                ToSnake(row.Status),
                row.Total,
                row.ItemCount,
                row.CreatedAt))
                .ToList(),
            total,
            page,
            perPage));
    }

    public async Task<ServiceResult<OrderDetailResponse>> GetDetailAsync(
        Guid userId,
        Guid orderId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        var order = await LoadDetailAsync(orderId, cancellationToken);

        if (order is null)
        {
            return ServiceResult<OrderDetailResponse>.Fail(404, "Order not found.");
        }

        if (!isAdmin && order.UserId != userId)
        {
            return ServiceResult<OrderDetailResponse>.Fail(
                403, "You do not have access to this order.");
        }

        return ServiceResult<OrderDetailResponse>.Ok(ToDetail(order));
    }

    public async Task<ServiceResult<PagedAdminOrdersResponse>> GetAdminListAsync(
        OrderStatus? status,
        Guid? userId,
        DateTimeOffset? dateFrom,
        DateTimeOffset? dateTo,
        int page,
        int perPage,
        CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        perPage = Math.Clamp(perPage, 1, 100);

        var query = _db.Orders.AsNoTracking();

        if (status is not null)
        {
            query = query.Where(order => order.Status == status);
        }

        if (userId is not null)
        {
            query = query.Where(order => order.UserId == userId);
        }

        if (dateFrom is not null)
        {
            query = query.Where(order => order.CreatedAt >= dateFrom);
        }

        if (dateTo is not null)
        {
            var exclusiveEnd = new DateTimeOffset(
                dateTo.Value.UtcDateTime.Date.AddDays(1), TimeSpan.Zero);

            query = query.Where(order => order.CreatedAt < exclusiveEnd);
        }

        var total = await query.CountAsync(cancellationToken);

        var revenue = await query
            .Where(order =>
                order.Status == OrderStatus.Paid ||
                order.Status == OrderStatus.Shipped ||
                order.Status == OrderStatus.Delivered)
            .SumAsync(order => (decimal?)order.Total, cancellationToken) ?? 0m;

        var rows = await query
            .OrderByDescending(order => order.CreatedAt)
            .ThenByDescending(order => order.Id)
            .Skip((page - 1) * perPage)
            .Take(perPage)
            .Select(order => new
            {
                order.Id,
                order.Status,
                order.Total,
                ItemCount = order.Items.Count,
                order.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return ServiceResult<PagedAdminOrdersResponse>.Ok(
            new PagedAdminOrdersResponse(
                rows.Select(row => new OrderListItemResponse(
                    row.Id,
                    ToSnake(row.Status),
                    row.Total,
                    row.ItemCount,
                    row.CreatedAt))
                    .ToList(),
                total,
                page,
                perPage,
                Math.Round(revenue, 2, MidpointRounding.AwayFromZero)));
    }

    public async Task<ServiceResult<OrderDetailResponse>> UpdateStatusAsync(
        Guid orderId,
        Guid adminUserId,
        UpdateOrderStatusRequest request,
        CancellationToken cancellationToken)
    {
        var order = await _db.Orders
            .SingleOrDefaultAsync(item => item.Id == orderId, cancellationToken);

        if (order is null)
        {
            return ServiceResult<OrderDetailResponse>.Fail(404, "Order not found.");
        }

        var target = request.Status!.Value;

        if (!OrderStateMachine.IsAdminTransition(target))
        {
            return ServiceResult<OrderDetailResponse>.Fail(
                409, "Admins cannot set that order status.");
        }

        if (target == order.Status)
        {
            return ServiceResult<OrderDetailResponse>.Fail(
                409, "Order is already in that status.");
        }

        if (!OrderStateMachine.CanTransition(order.Status, target))
        {
            return ServiceResult<OrderDetailResponse>.Fail(
                409,
                $"Invalid status transition from {ToSnake(order.Status)} " +
                $"to {ToSnake(target)}.");
        }

        var now = DateTimeOffset.UtcNow;
        var reason = string.IsNullOrWhiteSpace(request.Reason)
            ? $"admin:{ToSnake(target)}"
            : request.Reason.Trim();

        switch (target)
        {
            case OrderStatus.Shipped:
                if (string.IsNullOrWhiteSpace(request.TrackingNumber))
                {
                    return ServiceResult<OrderDetailResponse>.Fail(
                        422, "tracking_number is required when shipping an order.");
                }

                order.TrackingNumber = request.TrackingNumber.Trim();
                order.Carrier = string.IsNullOrWhiteSpace(request.Carrier)
                    ? "standard"
                    : request.Carrier.Trim();
                order.ShippedAt = now;
                break;

            case OrderStatus.Delivered:
                order.DeliveredAt = now;
                break;

            case OrderStatus.Cancelled:
                var windowDays = _configuration.GetValue(
                    "Orders:CancellationWindowDays", 30);

                if (order.PaidAt is not null &&
                    now > order.PaidAt.Value.AddDays(windowDays))
                {
                    return ServiceResult<OrderDetailResponse>.Fail(
                        409, "Cancellation window has expired.");
                }

                await CompensateCancellationAsync(
                    order, reason, cancellationToken);

                order.CancelledAt = now;
                order.CancelReason = reason;

                if (order.PaidAt is not null && order.PaymentIntentId is not null)
                {
                    order.CancelReason = $"{reason};refund_requested";
                }

                break;

            case OrderStatus.Disputed:
                // Disputes freeze refunds; no stock movement or refund here.
                break;
        }

        Transition(order, target, adminUserId, reason, now);
        order.UpdatedAt = now;

        var saga = await _db.SagaStates
            .SingleOrDefaultAsync(item => item.OrderId == orderId, cancellationToken);

        if (saga is not null && saga.State == OrderSagaStatus.AwaitingPayment)
        {
            saga.State = target == OrderStatus.Cancelled
                ? OrderSagaStatus.Failed
                : OrderSagaStatus.Completed;
            saga.FailureReason = target == OrderStatus.Cancelled ? reason : null;
            saga.CompletedAt = now;
            saga.UpdatedAt = now;
        }

        await PublishTransitionAsync(order, target, reason, now, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);

        var detail = await LoadDetailAsync(orderId, cancellationToken);

        _logger.LogInformation(
            "Admin {AdminUserId} moved order {OrderId} to {Status}",
            adminUserId,
            orderId,
            ToSnake(target));

        return ServiceResult<OrderDetailResponse>.Ok(ToDetail(detail!));
    }

    public async Task<bool> ConfirmPaymentAsync(
        PaymentSucceeded message,
        CancellationToken cancellationToken)
    {
        var order = await _db.Orders
            .SingleOrDefaultAsync(item => item.Id == message.OrderId, cancellationToken);

        if (order is null)
        {
            _logger.LogWarning(
                "PaymentSucceeded for unknown order {OrderId}", message.OrderId);

            return false;
        }

        if (order.Status != OrderStatus.PendingPayment)
        {
            // Duplicate delivery or an order already moved on; payment is idempotent.
            _logger.LogDebug(
                "Duplicate PaymentSucceeded ignored for order {OrderId} in status {Status}",
                order.Id,
                ToSnake(order.Status));

            return false;
        }

        var now = DateTimeOffset.UtcNow;

        await CommitStockAsync(order, cancellationToken);

        order.PaymentIntentId = string.IsNullOrWhiteSpace(message.PaymentIntentId)
            ? order.PaymentIntentId
            : message.PaymentIntentId;
        order.PaidAt = message.SucceededAt;
        order.UpdatedAt = now;

        Transition(order, OrderStatus.Paid, null, "payment_succeeded", now);

        await MarkSagaAsync(
            order.Id, OrderSagaStatus.Completed, null, now, cancellationToken);

        await _publisher.Publish(
            new OrderPaid(
                order.Id,
                order.UserId,
                order.Total,
                order.PaymentIntentId ?? message.PaymentIntentId,
                message.SucceededAt),
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Order {OrderId} confirmed paid (payment {PaymentId})",
            order.Id,
            message.PaymentId);

        return true;
    }

    public async Task<bool> FailPaymentAsync(
        PaymentFailed message,
        CancellationToken cancellationToken)
    {
        var order = await _db.Orders
            .SingleOrDefaultAsync(item => item.Id == message.OrderId, cancellationToken);

        if (order is null)
        {
            _logger.LogWarning(
                "PaymentFailed for unknown order {OrderId}", message.OrderId);

            return false;
        }

        if (order.Status != OrderStatus.PendingPayment)
        {
            _logger.LogDebug(
                "Duplicate PaymentFailed ignored for order {OrderId} in status {Status}",
                order.Id,
                ToSnake(order.Status));

            return false;
        }

        var now = DateTimeOffset.UtcNow;
        var reason = string.IsNullOrWhiteSpace(message.Reason)
            ? "payment_failed"
            : $"payment_failed: {message.Reason}";

        await ReleaseAsync(order, "payment_failed", cancellationToken);

        Transition(order, OrderStatus.Cancelled, null, reason, now);

        order.CancelReason = reason;
        order.CancelledAt = now;
        order.UpdatedAt = now;

        await MarkSagaAsync(
            order.Id, OrderSagaStatus.Failed, reason, now, cancellationToken);

        await _publisher.Publish(
            new OrderCancelled(order.Id, order.UserId, reason, now),
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Order {OrderId} cancelled after payment failure", order.Id);

        return true;
    }

    /// <summary>
    /// Cancels checkouts whose payment window elapsed without a payment result,
    /// returning reserved stock through the saga compensation path.
    /// </summary>
    public async Task<int> SweepExpiredAsync(CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;

        var expired = await _db.SagaStates
            .Include(saga => saga.Order)
            .Where(saga =>
                saga.State == OrderSagaStatus.AwaitingPayment &&
                saga.ExpiresAt <= now)
            .ToListAsync(cancellationToken);

        foreach (var saga in expired)
        {
            var order = saga.Order;

            if (order is null || order.Status != OrderStatus.PendingPayment)
            {
                saga.State = order?.Status == OrderStatus.Paid
                    ? OrderSagaStatus.Completed
                    : OrderSagaStatus.Failed;
                saga.FailureReason = "payment_timeout";
                saga.CompletedAt = now;
                saga.UpdatedAt = now;

                continue;
            }

            await ReleaseAsync(order, "payment_timeout", cancellationToken);

            Transition(
                order, OrderStatus.Cancelled, null, "payment_timeout", now);

            order.CancelReason = "Payment timed out";
            order.CancelledAt = now;
            order.UpdatedAt = now;

            saga.State = OrderSagaStatus.Expired;
            saga.FailureReason = "payment_timeout";
            saga.CompletedAt = now;
            saga.UpdatedAt = now;

            await _publisher.Publish(
                new OrderCancelled(
                    order.Id,
                    order.UserId,
                    "payment_timeout",
                    now),
                cancellationToken);
        }

        if (expired.Count > 0)
        {
            await _db.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Expired {Count} abandoned checkout(s)", expired.Count);
        }

        return expired.Count;
    }

    private async Task<OrderCreateResult?> FindIdempotentAsync(
        Guid userId,
        string key,
        string requestHash,
        CancellationToken cancellationToken)
    {
        var record = await _db.IdempotencyRecords
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.UserId == userId && item.Key == key,
                cancellationToken);

        if (record is null)
        {
            return null;
        }

        if (!string.Equals(record.RequestHash, requestHash, StringComparison.Ordinal))
        {
            _logger.LogWarning(
                "Idempotency key reused with a different request by user {UserId}",
                userId);

            return Failure(
                422, "Idempotency key was reused with a different request.");
        }

        var response = JsonSerializer.Deserialize<CreateOrderResponse>(
            record.ResponseJson, StoredJson);

        if (response is not null)
        {
            _logger.LogInformation(
                "Idempotent checkout replayed for order {OrderId} (user {UserId})",
                record.OrderId,
                userId);
        }

        return response is null
            ? null
            : new OrderCreateResult(200, response, null, null);
    }

    private Order BuildOrder(
        Guid orderId,
        Guid userId,
        CreateOrderRequest request,
        AddressSnapshot address,
        CartSnapshot cart,
        IReadOnlyDictionary<Guid, VariantSnapshot> variants,
        Guid? reservationId,
        decimal subtotal,
        decimal discount,
        decimal total,
        DateTimeOffset now)
    {
        var order = new Order
        {
            Id = orderId,
            UserId = userId,
            Status = OrderStatus.PendingPayment,
            Subtotal = subtotal,
            Discount = discount,
            Total = total,
            Currency = "USD",
            CouponCode = string.IsNullOrWhiteSpace(request.CouponCode)
                ? null
                : request.CouponCode.Trim().ToUpperInvariant(),
            ReservationId = reservationId,
            AddressId = address.Id,
            AddressLabel = address.Label,
            Street = address.Street,
            City = address.City,
            State = address.State,
            Zip = address.Zip,
            Country = address.Country,
            CreatedAt = now,
            UpdatedAt = now
        };

        foreach (var line in cart.Items)
        {
            variants.TryGetValue(line.VariantId, out var variant);

            order.Items.Add(new OrderItem
            {
                OrderId = orderId,
                ProductId = line.ProductId,
                VariantId = line.VariantId,
                ProductName = variant?.ProductName ?? "Product",
                VariantLabel = BuildVariantLabel(variant),
                Sku = variant?.Sku,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice,
                LineTotal = Math.Round(
                    line.UnitPrice * line.Quantity,
                    2,
                    MidpointRounding.AwayFromZero)
            });
        }

        order.StatusHistory.Add(new OrderStatusHistory
        {
            OrderId = orderId,
            FromStatus = null,
            ToStatus = OrderStatus.PendingPayment,
            Reason = "checkout",
            CreatedAt = now
        });

        return order;
    }

    private async Task CompensateCancellationAsync(
        Order order,
        string reason,
        CancellationToken cancellationToken)
    {
        if (order.ReservationId is not null)
        {
            if (order.PaidAt is not null)
            {
                await TryStockAsync(
                    () => _products.RestockAsync(
                        order.Id, order.ReservationId.Value, cancellationToken),
                    "restock",
                    order.Id);
            }
            else
            {
                await ReleaseAsync(order, reason, cancellationToken);
            }
        }

        if (order.PaidAt is not null &&
            !string.IsNullOrWhiteSpace(order.PaymentIntentId))
        {
            try
            {
                await _payments.RefundAsync(
                    order.PaymentIntentId,
                    order.Total,
                    reason,
                    cancellationToken);

                _logger.LogInformation(
                    "Refund requested for cancelled order {OrderId} (payment intent {PaymentIntentId})",
                    order.Id,
                    order.PaymentIntentId);
            }
            catch (ServiceUnavailableException exception)
            {
                _logger.LogError(
                    exception,
                    "Refund request failed for order {OrderId}; manual follow-up required",
                    order.Id);
            }
        }
    }

    private Task ReleaseAsync(
        Order order,
        string reason,
        CancellationToken cancellationToken)
    {
        if (order.ReservationId is null)
        {
            return Task.CompletedTask;
        }

        return TryStockAsync(
            () => _products.ReleaseAsync(
                order.Id, order.ReservationId.Value, reason, cancellationToken),
            "release",
            order.Id);
    }

    private async Task CommitStockAsync(
        Order order,
        CancellationToken cancellationToken)
    {
        if (order.ReservationId is null)
        {
            return;
        }

        await TryStockAsync(
            () => _products.CommitAsync(
                order.Id, order.ReservationId.Value, cancellationToken),
            "commit",
            order.Id);
    }

    private async Task TryStockAsync(
        Func<Task<bool>> action,
        string operation,
        Guid orderId)
    {
        try
        {
            var succeeded = await action();

            if (!succeeded)
            {
                _logger.LogError(
                    "Stock {Operation} returned a failure for order {OrderId}",
                    operation,
                    orderId);
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Stock {Operation} failed for order {OrderId}",
                operation,
                orderId);
        }
    }

    private async Task MarkSagaAsync(
        Guid orderId,
        OrderSagaStatus state,
        string? failureReason,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var saga = await _db.SagaStates
            .SingleOrDefaultAsync(item => item.OrderId == orderId, cancellationToken);

        if (saga is null)
        {
            return;
        }

        var fromState = saga.State;

        saga.State = state;
        saga.FailureReason = failureReason;
        saga.CompletedAt = now;
        saga.UpdatedAt = now;

        _logger.LogInformation(
            "Order saga for {OrderId} {FromState} -> {ToState}",
            orderId,
            fromState,
            state);
    }

    private Task PublishTransitionAsync(
        Order order,
        OrderStatus target,
        string reason,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        target switch
        {
            OrderStatus.Shipped => _publisher.Publish(
                new OrderShipped(
                    order.Id,
                    order.UserId,
                    order.TrackingNumber ?? string.Empty,
                    order.Carrier ?? "standard",
                    now),
                cancellationToken),
            OrderStatus.Delivered => _publisher.Publish(
                new OrderDelivered(order.Id, order.UserId, now),
                cancellationToken),
            OrderStatus.Cancelled => _publisher.Publish(
                new OrderCancelled(order.Id, order.UserId, reason, now),
                cancellationToken),
            _ => Task.CompletedTask
        };

    private void Transition(
        Order order,
        OrderStatus target,
        Guid? adminUserId,
        string reason,
        DateTimeOffset now)
    {
        var from = order.Status;
        order.Status = target;

        // Central saga boundary: every status change funnels through here.
        // The free-text reason is deliberately not logged.
        _logger.LogInformation(
            "Order {OrderId} {FromStatus} -> {ToStatus}",
            order.Id,
            ToSnake(from),
            ToSnake(target));

        order.StatusHistory.Add(new OrderStatusHistory
        {
            OrderId = order.Id,
            FromStatus = from,
            ToStatus = target,
            AdminUserId = adminUserId,
            Reason = reason,
            CreatedAt = now
        });
    }

    private async Task<Order?> LoadDetailAsync(
        Guid orderId,
        CancellationToken cancellationToken) =>
        await _db.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .Include(order => order.StatusHistory)
            .SingleOrDefaultAsync(order => order.Id == orderId, cancellationToken);

    private static OrderCreateResult Failure(int statusCode, string error) =>
        new(statusCode, null, error, null);

    private static string HashRequest(CreateOrderRequest request)
    {
        var canonical = string.Join(
            '|',
            request.AddressId?.ToString() ?? string.Empty,
            request.PaymentMethodId?.Trim().ToUpperInvariant() ?? string.Empty,
            request.CouponCode?.Trim().ToUpperInvariant() ?? string.Empty);

        return Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    private static string BuildVariantLabel(VariantSnapshot? variant)
    {
        if (variant is null)
        {
            return string.Empty;
        }

        var parts = new[] { variant.Size, variant.Color }
            .Where(part => !string.IsNullOrWhiteSpace(part))
            .ToList();

        return parts.Count > 0 ? string.Join(" / ", parts) : variant.Sku;
    }

    private static IReadOnlyList<OrderItemContract> ToItemContracts(Order order) =>
        order.Items
            .Select(item => new OrderItemContract(
                item.ProductId,
                item.VariantId,
                item.ProductName,
                item.VariantLabel,
                item.Quantity,
                item.UnitPrice,
                item.LineTotal))
            .ToList();

    private static OrderDetailResponse ToDetail(Order order) => new(
        order.Id,
        ToSnake(order.Status),
        order.Subtotal,
        order.Discount,
        order.Total,
        order.Currency,
        order.CouponCode,
        order.Items
            .Select(item => new OrderItemResponse(
                item.ProductId,
                item.VariantId,
                item.ProductName,
                item.VariantLabel,
                item.Sku,
                item.Quantity,
                item.UnitPrice,
                item.LineTotal))
            .ToList(),
        new OrderAddressResponse(
            order.AddressId,
            order.AddressLabel,
            order.Street,
            order.City,
            order.State,
            order.Zip,
            order.Country),
        new PaymentSummaryResponse(
            order.PaymentIntentId,
            order.PaidAt is not null
                ? "succeeded"
                : order.Status == OrderStatus.Cancelled
                    ? "cancelled"
                    : "pending"),
        order.TrackingNumber,
        order.Carrier,
        order.CancelReason,
        order.CreatedAt,
        order.UpdatedAt,
        order.PaidAt,
        order.ShippedAt,
        order.DeliveredAt,
        order.CancelledAt);

    private static string ToSnake(OrderStatus status) =>
        JsonNamingPolicy.SnakeCaseLower.ConvertName(status.ToString());
}
