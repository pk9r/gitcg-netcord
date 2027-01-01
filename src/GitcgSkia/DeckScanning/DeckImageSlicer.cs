using GitcgSharp.Shared.DeckScanning;
using SkiaSharp;

namespace GitcgSkia.DeckScanning;

public sealed record DecodedDeckCanvas(
    SKBitmap Bitmap,
    DeckImageLayoutSpec Layout
) : IDisposable
{
    public void Dispose() => Bitmap.Dispose();
}

public static class DeckImageSlicer
{
    private static readonly SKSamplingOptions SamplingOptions = new(
        filter: SKFilterMode.Linear,
        mipmap: SKMipmapMode.Linear
    );

    private static readonly HashSet<SKEncodedImageFormat> AllowedEncodedFormats =
    [
        SKEncodedImageFormat.Png,
        SKEncodedImageFormat.Jpeg,
        SKEncodedImageFormat.Webp
    ];

    public static bool TryDecodeAndNormalize(
        ReadOnlyMemory<byte> imageBytes,
        string? contentType,
        DeckImageScannerOptions options,
        DeckImageLayoutSpec layout,
        out DecodedDeckCanvas? canvas,
        out DeckScanFailureReason failureReason,
        out string? errorMessage
    )
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(layout);

        canvas = null;
        failureReason = DeckScanFailureReason.None;
        errorMessage = null;

        if (!ValidateInputBytesAndMime(imageBytes, contentType, options, out failureReason, out errorMessage))
            return false;

        using var skData = SKData.CreateCopy(imageBytes.Span);
        using var codec = SKCodec.Create(skData);
        if (!ValidateCodecAndLayout(codec, options, layout, out failureReason, out errorMessage))
            return false;

        var normalized = DecodeAndNormalizeBitmap(codec!, layout, out failureReason, out errorMessage);
        if (normalized is null)
            return false;

        canvas = new DecodedDeckCanvas(normalized, layout);
        return true;
    }

    private static bool ValidateInputBytesAndMime(
        ReadOnlyMemory<byte> imageBytes,
        string? contentType,
        DeckImageScannerOptions options,
        out DeckScanFailureReason failureReason,
        out string? errorMessage
    )
    {
        if (imageBytes.IsEmpty)
        {
            failureReason = DeckScanFailureReason.InvalidImage;
            errorMessage = "The uploaded image is empty.";
            return false;
        }

        if (imageBytes.Length > options.MaxFileSizeBytes)
        {
            failureReason = DeckScanFailureReason.FileTooLarge;
            errorMessage = $"Image exceeds the maximum allowed size of {options.MaxFileSizeBytes / (1024 * 1024)} MB.";
            return false;
        }

        if (!IsContentTypeAllowed(contentType, options.AllowedContentTypes))
        {
            failureReason = DeckScanFailureReason.UnsupportedMediaType;
            errorMessage = "Unsupported image format. Please upload a PNG, JPEG, or WebP image.";
            return false;
        }

        failureReason = DeckScanFailureReason.None;
        errorMessage = null;
        return true;
    }

    private static bool ValidateCodecAndLayout(
        SKCodec? codec,
        DeckImageScannerOptions options,
        DeckImageLayoutSpec layout,
        out DeckScanFailureReason failureReason,
        out string? errorMessage
    )
    {
        if (codec is null)
        {
            failureReason = DeckScanFailureReason.InvalidImage;
            errorMessage = "Failed to read image headers. The file may be corrupted or not a valid image.";
            return false;
        }

        if (!AllowedEncodedFormats.Contains(codec.EncodedFormat))
        {
            failureReason = DeckScanFailureReason.UnsupportedMediaType;
            errorMessage = "Unsupported encoded image format. Please upload a PNG, JPEG, or WebP image.";
            return false;
        }

        var width = codec.Info.Width;
        var height = codec.Info.Height;
        if (width <= 0 || height <= 0)
        {
            failureReason = DeckScanFailureReason.InvalidImage;
            errorMessage = "Image has invalid dimensions.";
            return false;
        }

        if (width > options.MaxDimensionPx ||
            height > options.MaxDimensionPx ||
            (long)width * height > options.MaxPixels)
        {
            failureReason = DeckScanFailureReason.ImageTooLarge;
            errorMessage = $"Image dimensions ({width}x{height}) exceed the maximum safe limit ({options.MaxDimensionPx}px / {options.MaxPixels:N0} pixels).";
            return false;
        }

        if (!layout.IsAspectRatioCompatible(width, height, options.AspectRatioTolerance))
        {
            failureReason = DeckScanFailureReason.UnsupportedLayout;
            errorMessage = $"Unsupported deck image layout ({width}x{height}). Expected an in-game exported deck image matching the {layout.ReferenceWidth}x{layout.ReferenceHeight} aspect ratio.";
            return false;
        }

        failureReason = DeckScanFailureReason.None;
        errorMessage = null;
        return true;
    }

    private static SKBitmap? DecodeAndNormalizeBitmap(
        SKCodec codec,
        DeckImageLayoutSpec layout,
        out DeckScanFailureReason failureReason,
        out string? errorMessage
    )
    {
        var width = codec.Info.Width;
        var height = codec.Info.Height;
        var decodeInfo = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var decoded = new SKBitmap(decodeInfo);

        var result = codec.GetPixels(decodeInfo, decoded.GetPixels());
        if (result != SKCodecResult.Success && result != SKCodecResult.IncompleteInput)
        {
            failureReason = DeckScanFailureReason.InvalidImage;
            errorMessage = $"Failed to decode image pixels ({result}).";
            return null;
        }

        failureReason = DeckScanFailureReason.None;
        errorMessage = null;

        if (width == layout.ReferenceWidth && height == layout.ReferenceHeight)
        {
            return decoded.Copy()
                ?? throw new InvalidOperationException("Failed to copy decoded deck image.");
        }

        var targetInfo = new SKImageInfo(
            layout.ReferenceWidth,
            layout.ReferenceHeight,
            SKColorType.Rgba8888,
            SKAlphaType.Premul
        );
        return decoded.Resize(targetInfo, SamplingOptions)
            ?? throw new InvalidOperationException("Failed to resize deck image to reference layout.");
    }

    public static SKBitmap SliceSlot(
        SKBitmap normalizedCanvas,
        DeckSlotRect slot,
        double innerCropRatio
    )
    {
        ArgumentNullException.ThrowIfNull(normalizedCanvas);
        ArgumentNullException.ThrowIfNull(slot);

        var clampedRatio = Math.Clamp(innerCropRatio, 0.0, 0.40);
        var insetX = (int)Math.Round(slot.Width * clampedRatio);
        var insetY = (int)Math.Round(slot.Height * clampedRatio);

        var srcX = Math.Clamp(slot.X + insetX, 0, Math.Max(0, normalizedCanvas.Width - 1));
        var srcY = Math.Clamp(slot.Y + insetY, 0, Math.Max(0, normalizedCanvas.Height - 1));
        var cropWidth = Math.Clamp(slot.Width - (insetX * 2), 1, normalizedCanvas.Width - srcX);
        var cropHeight = Math.Clamp(slot.Height - (insetY * 2), 1, normalizedCanvas.Height - srcY);

        var dstInfo = new SKImageInfo(cropWidth, cropHeight, SKColorType.Rgba8888, SKAlphaType.Premul);
        var slotBitmap = new SKBitmap(dstInfo);

        using var skCanvas = new SKCanvas(slotBitmap);
        skCanvas.Clear(SKColors.Transparent);
        skCanvas.DrawBitmap(
            normalizedCanvas,
            source: SKRectI.Create(srcX, srcY, cropWidth, cropHeight),
            dest: new SKRect(0, 0, cropWidth, cropHeight),
            sampling: SamplingOptions
        );

        return slotBitmap;
    }

    private static bool IsContentTypeAllowed(string? contentType, IReadOnlyList<string> allowedContentTypes)
    {
        if (string.IsNullOrWhiteSpace(contentType))
            return true;

        var semiIndex = contentType.IndexOf(';');
        var normalized = (semiIndex >= 0 ? contentType[..semiIndex] : contentType).Trim();

        for (var i = 0; i < allowedContentTypes.Count; i++)
        {
            if (string.Equals(normalized, allowedContentTypes[i], StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
