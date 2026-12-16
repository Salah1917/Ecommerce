using Ecommerce.Contracts.Enums;
using Ecommerce.Contracts.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using ProductService.Api.Contracts;
using ProductService.Api.Data;
using ProductService.Api.Entities;

namespace ProductService.Api.Services;

public sealed record StockReserveResult(
    int StatusCode,
    StockReservationResponse? Reservation,
    IReadOnlyList<UnavailableItemResponse>? UnavailableItems,
    string? Error)
{
    public bool Succeeded => StatusCode is >= 200 and < 300;
}

/// <summary>
/// Atomic variant-level stock reservations used by the order checkout saga.
/// Reservations expire so abandoned checkouts return stock automatically.
/// </summary>
public sealed class StockManager
{
    private readonly ProductDbContext _db;
    private readonly IPublishEndpoint _publisher;
    private readonly IConfiguration _configuration;
    private readonly ILogger<StockManager> _logger;

    public StockManager(
        ProductDbContext db,
        IPublishEndpoint publisher,
        IConfiguration configuration,
        ILogger<StockManager> logger)
    {
        _db = db;
        _publisher = publisher;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<StockReserveResult> ReserveAsync(
        StockReserveRequest request,
        CancellationToken cancellationToken)
    {
        if (request.OrderId == Guid.Empty || request.Items.Count == 0)
        {
            return new StockReserveResult(
                422, null, null, "order_id and at least one item are required.");
        }

        var lines = request.Items
            .GroupBy(item => item.VariantId)
            .Select(group => new StockLine(
                group.Key,
                group.Sum(item => item.Quantity)))
            .ToList();

        if (lines.Any(line => line.Quantity <= 0 || line.Quantity > 1_000))
        {
            return new StockReserveResult(
                422, null, null, "Item quantities must be between 1 and 1000.");
        }

        var ids = lines.Select(line => line.VariantId).ToList();

        var variants = await _db.Variants
            .Where(variant => ids.Contains(variant.Id))
            .ToListAsync(cancellationToken);

        var byId = variants.ToDictionary(variant => variant.Id);
        var unavailable = new List<UnavailableItemResponse>();

        foreach (var line in lines)
        {
            if (!byId.TryGetValue(line.VariantId, out var variant))
            {
                unavailable.Add(new UnavailableItemResponse(line.VariantId, line.Quantity, 0));
            }
            else if (variant.Stock < line.Quantity)
            {
                unavailable.Add(new UnavailableItemResponse(
                    line.VariantId, line.Quantity, variant.Stock));
            }
        }

        if (unavailable.Count > 0)
        {
            await PublishFailureAsync(request.OrderId, unavailable, cancellationToken);
            return new StockReserveResult(409, null, unavailable, "Insufficient stock.");
        }

        var now = DateTimeOffset.UtcNow;
        var expiresAt = now.AddMinutes(
            _configuration.GetValue("Stock:ReservationMinutes", 15));

        var reservation = new StockReservation
        {
            OrderId = request.OrderId,
            Status = StockReservationStatus.Reserved,
            ExpiresAt = expiresAt,
            CreatedAt = now,
            UpdatedAt = now
        };

        foreach (var line in lines)
        {
            var variant = byId[line.VariantId];

            reservation.Items.Add(new StockReservationItem
            {
                ReservationId = reservation.Id,
                VariantId = variant.Id,
                ProductId = variant.ProductId,
                Quantity = line.Quantity,
                UnitPrice = variant.Price
            });
        }

        if (_db.Database.IsRelational())
        {
            await using var transaction = await _db.Database
                .BeginTransactionAsync(cancellationToken);

            foreach (var line in lines)
            {
                var affected = await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"""
                     UPDATE product_variants
                     SET stock = stock - {line.Quantity}, updated_at = {now}
                     WHERE id = {line.VariantId} AND stock >= {line.Quantity}
                     """,
                    cancellationToken);

                if (affected == 0)
                {
                    await transaction.RollbackAsync(cancellationToken);

                    var available = await _db.Variants
                        .AsNoTracking()
                        .Where(variant => variant.Id == line.VariantId)
                        .Select(variant => variant.Stock)
                        .FirstOrDefaultAsync(cancellationToken);

                    var failed = new List<UnavailableItemResponse>
                    {
                        new(line.VariantId, line.Quantity, available)
                    };

                    await PublishFailureAsync(request.OrderId, failed, cancellationToken);

                    return new StockReserveResult(
                        409, null, failed, "Insufficient stock.");
                }
            }

            _db.StockReservations.Add(reservation);

            await _publisher.Publish(
                new StockReserved(request.OrderId, reservation.Id, expiresAt),
                cancellationToken);

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        else
        {
            foreach (var line in lines)
            {
                byId[line.VariantId].Stock -= line.Quantity;
                byId[line.VariantId].UpdatedAt = now;
            }

            _db.StockReservations.Add(reservation);

            await _publisher.Publish(
                new StockReserved(request.OrderId, reservation.Id, expiresAt),
                cancellationToken);

            await _db.SaveChangesAsync(cancellationToken);
        }

        _logger.LogInformation(
            "Reserved stock for order {OrderId} (reservation {ReservationId}, {Count} lines)",
            request.OrderId,
            reservation.Id,
            reservation.Items.Count);

        return new StockReserveResult(
            201,
            new StockReservationResponse(
                reservation.Id,
                reservation.OrderId,
                reservation.Status.ToString().ToLowerInvariant(),
                reservation.ExpiresAt),
            null,
            null);
    }

    public async Task<ServiceResult<StockReservationResponse>> ReleaseAsync(
        Guid orderId,
        Guid reservationId,
        CancellationToken cancellationToken)
    {
        var reservation = await _db.StockReservations
            .Include(item => item.Items)
            .SingleOrDefaultAsync(item => item.Id == reservationId, cancellationToken);

        if (reservation is null || reservation.OrderId != orderId)
        {
            return ServiceResult<StockReservationResponse>.Fail(
                404, "Reservation not found.");
        }

        if (reservation.Status == StockReservationStatus.Committed)
        {
            return ServiceResult<StockReservationResponse>.Fail(
                409, "Reservation is already committed.");
        }

        if (reservation.Status is StockReservationStatus.Released
            or StockReservationStatus.Expired)
        {
            return ServiceResult<StockReservationResponse>.Ok(ToResponse(reservation));
        }

        await ReturnStockAsync(reservation, cancellationToken);

        reservation.Status = StockReservationStatus.Released;
        reservation.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Released stock reservation {ReservationId} for order {OrderId}",
            reservation.Id,
            orderId);

        return ServiceResult<StockReservationResponse>.Ok(ToResponse(reservation));
    }

    public async Task<ServiceResult<StockReservationResponse>> CommitAsync(
        Guid orderId,
        Guid reservationId,
        CancellationToken cancellationToken)
    {        var reservation = await _db.StockReservations
            .SingleOrDefaultAsync(item => item.Id == reservationId, cancellationToken);

        if (reservation is null || reservation.OrderId != orderId)
        {
            return ServiceResult<StockReservationResponse>.Fail(
                404, "Reservation not found.");
        }

        if (reservation.Status == StockReservationStatus.Committed)
        {
            return ServiceResult<StockReservationResponse>.Ok(ToResponse(reservation));
        }

        if (reservation.Status != StockReservationStatus.Reserved)
        {
            return ServiceResult<StockReservationResponse>.Fail(
                409, "Only an active reservation can be committed.");
        }

        reservation.Status = StockReservationStatus.Committed;
        reservation.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Committed stock reservation {ReservationId} for order {OrderId}",
            reservation.Id,
            orderId);

        return ServiceResult<StockReservationResponse>.Ok(ToResponse(reservation));
    }

    /// <summary>
    /// Returns stock for a committed reservation after a paid order is cancelled.
    /// Active reservations must go through <see cref="ReleaseAsync"/> instead.
    /// </summary>
    public async Task<ServiceResult<StockReservationResponse>> RestockAsync(
        Guid orderId,
        Guid reservationId,
        CancellationToken cancellationToken)
    {
        var reservation = await _db.StockReservations
            .Include(item => item.Items)
            .SingleOrDefaultAsync(item => item.Id == reservationId, cancellationToken);

        if (reservation is null || reservation.OrderId != orderId)
        {
            return ServiceResult<StockReservationResponse>.Fail(
                404, "Reservation not found.");
        }

        if (reservation.Status is StockReservationStatus.Released
            or StockReservationStatus.Expired)
        {
            return ServiceResult<StockReservationResponse>.Ok(ToResponse(reservation));
        }

        if (reservation.Status != StockReservationStatus.Committed)
        {
            return ServiceResult<StockReservationResponse>.Fail(
                409, "Only a committed reservation can be restocked.");
        }

        await ReturnStockAsync(reservation, cancellationToken);

        reservation.Status = StockReservationStatus.Released;
        reservation.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Restocked committed reservation {ReservationId} for order {OrderId}",
            reservation.Id,
            orderId);

        return ServiceResult<StockReservationResponse>.Ok(ToResponse(reservation));
    }

    public async Task<int> SweepExpiredAsync(CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;

        var expired = await _db.StockReservations
            .Include(reservation => reservation.Items)
            .Where(reservation =>
                reservation.Status == StockReservationStatus.Reserved &&
                reservation.ExpiresAt <= now)
            .ToListAsync(cancellationToken);

        foreach (var reservation in expired)
        {
            await ReturnStockAsync(reservation, cancellationToken);
            reservation.Status = StockReservationStatus.Expired;
            reservation.UpdatedAt = now;
        }

        if (expired.Count > 0)
        {
            await _db.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Expired {Count} abandoned stock reservations", expired.Count);
        }

        return expired.Count;
    }

    public async Task<IReadOnlyList<VariantLookupResponse>> LookupVariantsAsync(
        IReadOnlyCollection<Guid> variantIds,
        CancellationToken cancellationToken)
    {
        var ids = variantIds.Distinct().Take(100).ToList();

        if (ids.Count == 0)
        {
            return [];
        }

        return await _db.Variants
            .AsNoTracking()
            .Where(variant => ids.Contains(variant.Id))
            .Select(variant => new VariantLookupResponse(
                variant.Id,
                variant.ProductId,
                variant.Product!.Name,
                variant.Product.Slug,
                variant.Sku,
                variant.Size,
                variant.Color,
                variant.Price,
                variant.Stock,
                variant.Product.Status.ToString().ToLowerInvariant(),
                variant.Product.Images
                    .OrderBy(image => image.SortOrder)
                    .Select(image => image.Url)
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken);
    }

    private async Task ReturnStockAsync(
        StockReservation reservation,
        CancellationToken cancellationToken)
    {
        var ids = reservation.Items.Select(item => item.VariantId).Distinct().ToList();

        var variants = await _db.Variants
            .Where(variant => ids.Contains(variant.Id))
            .ToListAsync(cancellationToken);

        var byId = variants.ToDictionary(variant => variant.Id);
        var now = DateTimeOffset.UtcNow;

        foreach (var item in reservation.Items)
        {
            if (byId.TryGetValue(item.VariantId, out var variant))
            {
                variant.Stock += item.Quantity;
                variant.UpdatedAt = now;
            }
        }
    }

    private async Task PublishFailureAsync(
        Guid orderId,
        IReadOnlyList<UnavailableItemResponse> unavailable,
        CancellationToken cancellationToken)
    {
        await _publisher.Publish(
            new StockReservationFailed(
                orderId,
                unavailable
                    .Select(item => new UnavailableItem(
                        item.VariantId,
                        item.RequestedQuantity,
                        item.AvailableQuantity))
                    .ToList()),
            cancellationToken);

        // Persists the outbox message when outbox publishing is enabled.
        await _db.SaveChangesAsync(cancellationToken);
    }

    private static StockReservationResponse ToResponse(StockReservation reservation) => new(
        reservation.Id,
        reservation.OrderId,
        reservation.Status.ToString().ToLowerInvariant(),
        reservation.ExpiresAt);

    private sealed record StockLine(Guid VariantId, int Quantity);
}
