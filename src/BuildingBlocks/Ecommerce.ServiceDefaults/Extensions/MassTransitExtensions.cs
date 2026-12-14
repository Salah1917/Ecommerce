using System.Text.Json;
using Ecommerce.ServiceDefaults.Options;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Ecommerce.ServiceDefaults.Extensions;

/// <summary>
/// MassTransit/RabbitMQ conventions shared by every service.
/// </summary>
public static class MassTransitExtensions
{
    /// <summary>
    /// Registers MassTransit with the RabbitMQ transport, exponential retry, and
    /// kebab-case receive endpoint names. Consumers are configured through
    /// <paramref name="configureConsumers"/>.
    /// </summary>
    public static IHostApplicationBuilder AddEcommerceMassTransit(
        this IHostApplicationBuilder builder,
        Action<IBusRegistrationConfigurator>? configureConsumers = null)
    {
        var options = builder.Configuration
            .GetSection(RabbitMqOptions.SectionName)
            .Get<RabbitMqOptions>() ?? new RabbitMqOptions();

        builder.Services.Configure<RabbitMqOptions>(
            builder.Configuration.GetSection(RabbitMqOptions.SectionName));

        builder.Services.AddMassTransit(bus =>
        {
            configureConsumers?.Invoke(bus);

            bus.SetKebabCaseEndpointNameFormatter();

            var useInMemoryTransport =
                string.Equals(
                    builder.Configuration["Messaging:Transport"],
                    "in-memory",
                    StringComparison.OrdinalIgnoreCase) ||
                builder.Environment.IsEnvironment("Testing");

            if (useInMemoryTransport)
            {
                bus.UsingInMemory((context, memory) =>
                {
                    memory.ConfigureJsonSerializerOptions(ConfigureSnakeCaseJson);
                    memory.ConfigureEndpoints(context);
                });

                return;
            }

            bus.UsingRabbitMq((context, rabbit) =>
            {
                if (!string.IsNullOrWhiteSpace(options.Url) &&
                    Uri.TryCreate(options.Url, UriKind.Absolute, out var uri))
                {
                    rabbit.Host(uri, host =>
                    {
                        host.Username(options.Username);
                        host.Password(options.Password);
                    });
                }
                else
                {
                    rabbit.Host(options.Host, options.Port, options.VirtualHost, host =>
                    {
                        host.Username(options.Username);
                        host.Password(options.Password);
                    });
                }

                rabbit.UseMessageRetry(retry =>
                    retry.Exponential(
                        retryLimit: 3,
                        minInterval: TimeSpan.FromSeconds(1),
                        maxInterval: TimeSpan.FromSeconds(30),
                        intervalDelta: TimeSpan.FromSeconds(2)));

                rabbit.ConfigureJsonSerializerOptions(ConfigureSnakeCaseJson);

                rabbit.ConfigureEndpoints(context);
            });
        });

        return builder;
    }

    private static JsonSerializerOptions ConfigureSnakeCaseJson(JsonSerializerOptions json)
    {
        json.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
        json.DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower;
        return json;
    }

    /// <summary>
    /// Registers the EF Core inbox/outbox for a SQL-backed service. Call from the
    /// consumer registration block passed to <see cref="AddEcommerceMassTransit"/>.
    /// The DbContext model must call <c>AddInboxStateEntity</c>, <c>AddOutboxMessageEntity</c>,
    /// and <c>AddOutboxMessageConsumer</c> in <c>OnModelCreating</c>.
    /// </summary>
    public static IBusRegistrationConfigurator AddEcommerceEntityFrameworkOutbox<TDbContext>(
        this IBusRegistrationConfigurator bus,
        Action<IEntityFrameworkOutboxConfigurator>? configure = null)
        where TDbContext : DbContext
    {
        bus.AddEntityFrameworkOutbox<TDbContext>(outbox =>
        {
            outbox.UseSqlServer();
            outbox.UseBusOutbox();
            outbox.QueryDelay = TimeSpan.FromSeconds(1);
            outbox.DuplicateDetectionWindow = TimeSpan.FromMinutes(10);

            configure?.Invoke(outbox);
        });

        return bus;
    }

    /// <summary>
    /// Applies the EF Core outbox to a specific receive endpoint. Most consumers do not
    /// need this explicitly because <c>AddEntityFrameworkOutbox</c> installs a configuration
    /// observer; use it when an endpoint must opt in manually.
    /// </summary>
    public static void UseEcommerceEntityFrameworkOutbox<TDbContext>(
        this IReceiveEndpointConfigurator endpoint,
        IRegistrationContext context)
        where TDbContext : DbContext
    {
        endpoint.UseEntityFrameworkOutbox<TDbContext>(context);
    }
}
