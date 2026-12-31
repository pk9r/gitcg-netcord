using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using GitcgSharp.Shared.DeckScanning;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GitcgSkia.DeckScanning;

public sealed record CardArtworkFingerprint(
    int CardId,
    string Name,
    DeckCardKind Kind,
    CardArtworkDescriptor Descriptor
);

public sealed record CardFingerprintIndex(
    string Signature,
    string DescriptorVersion,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<CardArtworkFingerprint> RoleCards,
    IReadOnlyList<CardArtworkFingerprint> ActionCards
);

public sealed class CardFingerprintIndexService(
    ImageCacheService imageCacheService,
    HybridCache cache,
    IOptions<DeckImageScannerOptions> rawOptions,
    ILogger<CardFingerprintIndexService> logger
) : IDisposable
{
    private static readonly HybridCacheEntryOptions CacheProbeOptions = new()
    {
        Flags = HybridCacheEntryFlags.DisableUnderlyingData
            | HybridCacheEntryFlags.DisableLocalCacheWrite
            | HybridCacheEntryFlags.DisableDistributedCacheWrite
    };

    private readonly SemaphoreSlim _buildLock = new(1, 1);

    public async ValueTask<CardFingerprintIndex> GetOrBuildAsync(
        DeckCardCatalogSnapshot catalog,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var options = rawOptions.Value;
        var signature = ComputeCatalogSignature(
            catalog,
            CardArtworkDescriptorExtractor.DescriptorVersion,
            options.InnerCropRatio
        );

        var cacheKey = $"deck-scanner:fingerprints:{signature}";
        var cached = await TryGetCachedAsync(cacheKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        await _buildLock.WaitAsync(cancellationToken);
        try
        {
            // Re-check cache after acquiring lock so concurrent callers reuse a completed build.
            cached = await TryGetCachedAsync(cacheKey, cancellationToken);
            if (cached is not null)
            {
                return cached;
            }

            var index = await BuildIndexAsync(catalog, signature, options, cancellationToken);
            if (index.RoleCards.Count < catalog.RoleCards.Count ||
                index.ActionCards.Count < catalog.ActionCards.Count)
            {
                logger.LogWarning(
                    "Skipping long-term cache write for partial deck scanner fingerprint index {Signature} (roles: {RoleBuilt}/{RoleExpected}, actions: {ActionBuilt}/{ActionExpected}).",
                    signature,
                    index.RoleCards.Count,
                    catalog.RoleCards.Count,
                    index.ActionCards.Count,
                    catalog.ActionCards.Count
                );
                return index;
            }

            var cacheOptions = new HybridCacheEntryOptions
            {
                Expiration = options.FingerprintCacheTtl,
                LocalCacheExpiration = TimeSpan.FromHours(1)
            };

            await cache.SetAsync(
                key: cacheKey,
                value: index,
                options: cacheOptions,
                cancellationToken: cancellationToken
            );

            return index;
        }
        finally
        {
            _buildLock.Release();
        }
    }

    private ValueTask<CardFingerprintIndex?> TryGetCachedAsync(
        string cacheKey,
        CancellationToken cancellationToken
    ) => cache.GetOrCreateAsync<CardFingerprintIndex?>(
        key: cacheKey,
        factory: static _ => ValueTask.FromResult<CardFingerprintIndex?>(null),
        options: CacheProbeOptions,
        cancellationToken: cancellationToken
    );

    public void Dispose() => _buildLock.Dispose();

    internal async Task<CardFingerprintIndex> BuildIndexAsync(
        DeckCardCatalogSnapshot catalog,
        string signature,
        DeckImageScannerOptions options,
        CancellationToken cancellationToken
    )
    {
        if (catalog.RoleCards.Count == 0 || catalog.ActionCards.Count == 0)
        {
            throw new InvalidOperationException(
                $"Card catalog is incomplete (roles: {catalog.RoleCards.Count}, actions: {catalog.ActionCards.Count})."
            );
        }

        using var throttle = new SemaphoreSlim(Math.Max(1, options.MaxConcurrentArtworkDownloads));

        var roleFingerprints = await BuildEntriesAsync(catalog.RoleCards, throttle, options.InnerCropRatio, cancellationToken);
        var actionFingerprints = await BuildEntriesAsync(catalog.ActionCards, throttle, options.InnerCropRatio, cancellationToken);

        if (roleFingerprints.Count == 0 || actionFingerprints.Count == 0)
        {
            throw new InvalidOperationException(
                $"Failed to build deck scanner fingerprint index (roles built: {roleFingerprints.Count}, actions built: {actionFingerprints.Count})."
            );
        }

        logger.LogInformation(
            "Built deck scanner fingerprint index {Signature}: {RoleCount} role cards, {ActionCount} action cards.",
            signature,
            roleFingerprints.Count,
            actionFingerprints.Count
        );

        return new CardFingerprintIndex(
            Signature: signature,
            DescriptorVersion: CardArtworkDescriptorExtractor.DescriptorVersion,
            CreatedAtUtc: DateTimeOffset.UtcNow,
            RoleCards: roleFingerprints,
            ActionCards: actionFingerprints
        );
    }

    private async Task<List<CardArtworkFingerprint>> BuildEntriesAsync(
        IReadOnlyList<DeckCardCatalogEntry> entries,
        SemaphoreSlim throttle,
        double innerCropRatio,
        CancellationToken cancellationToken
    )
    {
        var tasks = entries.Select(entry => BuildSingleEntryAsync(entry, throttle, innerCropRatio, cancellationToken));
        var results = await Task.WhenAll(tasks);

        var list = new List<CardArtworkFingerprint>(results.Length);
        foreach (var item in results)
        {
            if (item is not null)
            {
                list.Add(item);
            }
        }

        return list;
    }

    private async Task<CardArtworkFingerprint?> BuildSingleEntryAsync(
        DeckCardCatalogEntry entry,
        SemaphoreSlim throttle,
        double innerCropRatio,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(entry.IconUri))
        {
            logger.LogWarning(
                "Skipping card {CardId} ({Name}) during fingerprint indexing because icon URI is empty.",
                entry.CardId,
                entry.Name
            );
            return null;
        }

        await throttle.WaitAsync(cancellationToken);
        try
        {
            using var bitmap = await imageCacheService.LoadHttpImageAsync(entry.IconUri);
            if (bitmap is null || bitmap.Handle == IntPtr.Zero || bitmap.Width <= 0 || bitmap.Height <= 0)
            {
                logger.LogWarning(
                    "Skipping card {CardId} ({Name}) during fingerprint indexing because artwork failed to decode from {IconUri}.",
                    entry.CardId,
                    entry.Name,
                    entry.IconUri
                );
                return null;
            }

            var descriptor = CardArtworkDescriptorExtractor.ExtractCropped(bitmap, innerCropRatio);
            return new CardArtworkFingerprint(entry.CardId, entry.Name, entry.Kind, descriptor);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Skipping card {CardId} ({Name}) during fingerprint indexing due to artwork download/decode error.",
                entry.CardId,
                entry.Name
            );
            return null;
        }
        finally
        {
            throttle.Release();
        }
    }

    public static string ComputeCatalogSignature(
        DeckCardCatalogSnapshot catalog,
        string descriptorVersion,
        double innerCropRatio
    )
    {
        var sb = new StringBuilder();
        sb.Append(descriptorVersion);
        sb.Append('|');
        sb.Append(innerCropRatio.ToString("F4", CultureInfo.InvariantCulture));
        sb.Append("|R:");

        foreach (var id in catalog.RoleCards.Select(x => x.CardId).Order())
        {
            sb.Append(id);
            sb.Append(',');
        }

        sb.Append("|A:");
        foreach (var id in catalog.ActionCards.Select(x => x.CardId).Order())
        {
            sb.Append(id);
            sb.Append(',');
        }

        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexStringLower(hashBytes);
    }
}
