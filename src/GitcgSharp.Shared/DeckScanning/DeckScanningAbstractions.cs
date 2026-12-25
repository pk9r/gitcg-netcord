namespace GitcgSharp.Shared.DeckScanning;

public interface IDeckCardCatalogProvider
{
    ValueTask<DeckCardCatalogSnapshot> GetCatalogAsync(
        string lang = "en-us",
        CancellationToken cancellationToken = default
    );
}

public interface IDeckCodeEncoder
{
    ValueTask<string?> EncodeAsync(
        IReadOnlyList<int> roleCardIds,
        IReadOnlyList<int> actionCardIds,
        string lang = "en-us",
        CancellationToken cancellationToken = default
    );
}

public interface IDeckImageScanFallback
{
    ValueTask<DeckImageScanResult?> TryFallbackAsync(
        DeckImageScanRequest request,
        DeckImageScanResult primaryResult,
        CancellationToken cancellationToken = default
    );
}

public sealed class NoOpDeckImageScanFallback : IDeckImageScanFallback
{
    public static NoOpDeckImageScanFallback Instance { get; } = new();

    public ValueTask<DeckImageScanResult?> TryFallbackAsync(
        DeckImageScanRequest request,
        DeckImageScanResult primaryResult,
        CancellationToken cancellationToken = default
    ) => ValueTask.FromResult<DeckImageScanResult?>(null);
}

public interface IDeckImageScannerService
{
    ValueTask<DeckImageScanResult> ScanAsync(
        DeckImageScanRequest request,
        CancellationToken cancellationToken = default
    );
}
