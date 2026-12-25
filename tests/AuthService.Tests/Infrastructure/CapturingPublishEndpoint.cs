using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AuthService.Tests.Infrastructure;

/// <summary>
/// Replaces the bus publish endpoint so tests can inspect the integration events
/// that would be written to the outbox.
/// </summary>
public sealed class CapturingPublishEndpoint : MassTransit.IPublishEndpoint
{
    private readonly ConcurrentQueue<object> _messages = new();

    public IReadOnlyList<object> Messages => _messages.ToArray();

    public IEnumerable<T> MessagesOf<T>() => _messages.OfType<T>();

    public Task Publish<T>(T message, CancellationToken cancellationToken = default)
        where T : class
    {
        _messages.Enqueue(message);
        return Task.CompletedTask;
    }

    public Task Publish<T>(
        T message,
        MassTransit.IPipe<MassTransit.PublishContext<T>> publishPipe,
        CancellationToken cancellationToken = default)
        where T : class
    {
        _messages.Enqueue(message);
        return Task.CompletedTask;
    }

    public Task Publish<T>(
        T message,
        MassTransit.IPipe<MassTransit.PublishContext> publishPipe,
        CancellationToken cancellationToken = default)
        where T : class
    {
        _messages.Enqueue(message);
        return Task.CompletedTask;
    }

    public Task Publish(object message, CancellationToken cancellationToken = default)
    {
        _messages.Enqueue(message);
        return Task.CompletedTask;
    }

    public Task Publish(
        object message,
        MassTransit.IPipe<MassTransit.PublishContext> publishPipe,
        CancellationToken cancellationToken = default)
    {
        _messages.Enqueue(message);
        return Task.CompletedTask;
    }

    public Task Publish(object message, Type messageType, CancellationToken cancellationToken = default)
    {
        _messages.Enqueue(message);
        return Task.CompletedTask;
    }

    public Task Publish(
        object message,
        Type messageType,
        MassTransit.IPipe<MassTransit.PublishContext> publishPipe,
        CancellationToken cancellationToken = default)
    {
        _messages.Enqueue(message);
        return Task.CompletedTask;
    }

    public Task Publish<T>(object values, CancellationToken cancellationToken = default)
        where T : class
    {
        _messages.Enqueue(values);
        return Task.CompletedTask;
    }

    public Task Publish<T>(
        object values,
        MassTransit.IPipe<MassTransit.PublishContext<T>> publishPipe,
        CancellationToken cancellationToken = default)
        where T : class
    {
        _messages.Enqueue(values);
        return Task.CompletedTask;
    }

    public Task Publish<T>(
        object values,
        MassTransit.IPipe<MassTransit.PublishContext> publishPipe,
        CancellationToken cancellationToken = default)
        where T : class
    {
        _messages.Enqueue(values);
        return Task.CompletedTask;
    }

    public MassTransit.ConnectHandle ConnectPublishObserver(MassTransit.IPublishObserver observer)
    {
        // No-op: this fake captures published messages for assertions.
        return EmptyConnectHandle.Instance;
    }

    private sealed class EmptyConnectHandle : MassTransit.ConnectHandle
    {
        public static readonly EmptyConnectHandle Instance = new();

        public void Disconnect()
        {
        }

        public void Dispose()
        {
        }
    }
}

/// <summary>
/// Shared snake_case serializer settings matching the public API contract.
/// </summary>
public static class TestJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) }
    };
}
