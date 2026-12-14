namespace Ecommerce.ServiceDefaults.Options;

/// <summary>
/// RabbitMQ settings used by the MassTransit transport.
/// Bind from the <c>RabbitMq</c> configuration section.
/// </summary>
public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string Host { get; set; } = "localhost";

    public ushort Port { get; set; } = 5672;

    public string VirtualHost { get; set; } = "/";

    public string Username { get; set; } = "guest";

    public string Password { get; set; } = "guest";

    /// <summary>
    /// Optional full AMQP URI. When set it overrides <see cref="Host"/> and <see cref="Port"/>.
    /// </summary>
    public string? Url { get; set; }
}
