using GitcgNetCord.MainApp.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GitcgNetCord.MainApp.Infrastructure;

public class MatchTrackingWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<MatchTrackingOptions> options,
    ILogger<MatchTrackingWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(Math.Max(1, options.Value.PollingIntervalMinutes));
        logger.LogInformation("MatchTrackingWorker started with interval {IntervalMinutes} minute(s).", interval.TotalMinutes);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Unexpected error in MatchTrackingWorker.");
            }

            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        logger.LogInformation("MatchTrackingWorker stopped.");
    }

    public async Task<MatchTrackingCycleResult> ProcessOnceAsync(CancellationToken cancellationToken = default)
    {
        using var scope = scopeFactory.CreateScope();
        var processor = scope.ServiceProvider.GetRequiredService<MatchTrackingProcessor>();
        return await processor.ProcessPendingAccountsAsync(cancellationToken);
    }
}
