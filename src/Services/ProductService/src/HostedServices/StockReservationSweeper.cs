using ProductService.Api.Services;

namespace ProductService.Api.HostedServices;

/// <summary>
/// Periodically releases stock held by abandoned checkout reservations.
/// </summary>
public sealed class StockReservationSweeper : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<StockReservationSweeper> _logger;

    public StockReservationSweeper(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<StockReservationSweeper> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var seconds = _configuration.GetValue("Stock:SweepSeconds", 60);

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
                var stock = scope.ServiceProvider.GetRequiredService<StockManager>();

                await stock.SweepExpiredAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception, "Failed to sweep expired stock reservations");
            }
        }
    }
}
