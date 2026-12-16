namespace Ecommerce.Contracts.Events;

/// <summary>
/// Published by the Order Service after checkout completes so the Cart Service can drop Redis state.
/// </summary>
public sealed record CartCleared(
    Guid UserId,
    Guid? OrderId,
    DateTimeOffset ClearedAt);
