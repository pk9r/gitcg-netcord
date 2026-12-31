using System.Diagnostics;
using GitcgSharp.Shared.DeckScanning;
using GitcgSkia.DeckScanning;

namespace GitcgNetCord.MainApp.Infrastructure;

/// <summary>
/// Warms the shared deck scanner card fingerprint index once in the background after startup
/// so the first deck image scan avoids cold HoYoLAB artwork downloads.
/// </summary>
public sealed class DeckFingerprintWarmupWorker(
    IDeckCardCatalogProvider catalogProvider,
    CardFingerprintIndexService fingerprintIndexService,
    ILogger<DeckFingerprintWarmupWorker> logger
) : BackgroundService
{
    internal const string WarmupLanguage = "en-us";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Yield immediately so host startup, /health, and Discord gateway login are never blocked.
        await Task.Yield();
        await WarmUpAsync(stoppingToken);
    }

    internal async Task WarmUpAsync(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var catalog = await catalogProvider.GetCatalogAsync(WarmupLanguage, cancellationToken);
            var index = await fingerprintIndexService.GetOrBuildAsync(catalog, cancellationToken);
            stopwatch.Stop();

            logger.LogInformation(
                "Deck scanner fingerprint warmup completed in {ElapsedMs} ms (signature: {Signature}, roles: {RoleCount}/{RoleExpected}, actions: {ActionCount}/{ActionExpected}).",
                stopwatch.ElapsedMilliseconds,
                index.Signature,
                index.RoleCards.Count,
                catalog.RoleCards.Count,
                index.ActionCards.Count,
                catalog.ActionCards.Count
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("Deck scanner fingerprint warmup canceled during shutdown.");
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            logger.LogWarning(
                ex,
                "Deck scanner fingerprint warmup failed after {ElapsedMs} ms. First scan request will retry lazily.",
                stopwatch.ElapsedMilliseconds
            );
        }
    }
}
