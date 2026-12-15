using System.Collections.Concurrent;

namespace PaymentService.Tests.Infrastructure;

/// <summary>
/// Replaces the bus publish endpoint so tests can inspect integration events.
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

    public Task Publish(
        object message,
        Type messageType,
        CancellationToken cancellationToken = default)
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

    public MassTransit.ConnectHandle ConnectPublishObserver(
        MassTransit.IPublishObserver observer) =>
        EmptyConnectHandle.Instance;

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
