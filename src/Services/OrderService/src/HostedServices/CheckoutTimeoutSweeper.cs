using OrderService.Api.Services;

namespace OrderService.Api.HostedServices;

/// <summary>
/// Cancels and compensates checkouts whose payment window has elapsed. Runs the
/// same saga expiry path used by tests through <see cref="OrderManager"/>.
/// </summary>
public sealed class CheckoutTimeoutSweeper : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CheckoutTimeoutSweeper> _logger;

    public CheckoutTimeoutSweeper(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<CheckoutTimeoutSweeper> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var seconds = _configuration.GetValue("Orders:SweepSeconds", 60);

        if (seconds <= 0)
        {
            return;
        }

        var interval = TimeSpan.FromSeconds(seconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var orders = scope.ServiceProvider.GetRequiredService<OrderManager>();

                await orders.SweepExpiredAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Failed to sweep expired checkouts");
            }
        }
    }
}
