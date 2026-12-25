namespace GitcgSharp.Shared.DeckScanning;

public sealed class DeckImageScannerOptions
{
    public const string ConfigurationSectionName = "DeckImageScanner";

    public const long DefaultMaxFileSizeBytes = 10L * 1024 * 1024;
    public const int DefaultMaxDimensionPx = 4096;
    public const long DefaultMaxPixels = 16_000_000;

    public long MaxFileSizeBytes { get; set; } = DefaultMaxFileSizeBytes;

    public int MaxDimensionPx { get; set; } = DefaultMaxDimensionPx;

    public long MaxPixels { get; set; } = DefaultMaxPixels;

    public double AspectRatioTolerance { get; set; } = 0.03;

    public double InnerCropRatio { get; set; } = 0.09;

    /// <summary>
    /// Minimum combined similarity score (0..1) before a slot is flagged for review.
    /// </summary>
    public double ConfidenceThreshold { get; set; } = 0.80;

    /// <summary>
    /// Minimum gap between top-1 and top-2 candidate scores before a slot is flagged for review.
    /// </summary>
    public double MinScoreMargin { get; set; } = 0.03;

    public int MaxConcurrentArtworkDownloads { get; set; } = 6;

    public int MaxAttachmentsPerMessage { get; set; } = 4;

    public TimeSpan FingerprintCacheTtl { get; set; } = TimeSpan.FromDays(1);

    public string[] AllowedContentTypes { get; set; } =
    [
        "image/png",
        "image/jpeg",
        "image/webp"
    ];
}
