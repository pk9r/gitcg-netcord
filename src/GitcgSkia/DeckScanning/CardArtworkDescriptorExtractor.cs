using System.Numerics;
using SkiaSharp;

namespace GitcgSkia.DeckScanning;

public sealed record CardArtworkDescriptor(
    byte[] RgbThumbnail,
    ulong HorizontalDHash,
    ulong VerticalDHash
);

public static class CardArtworkDescriptorExtractor
{
    public const string DescriptorVersion = "rgb24x40-dhash9x8-v1";
    public const int ThumbnailWidth = 24;
    public const int ThumbnailHeight = 40;
    public const int RgbByteLength = ThumbnailWidth * ThumbnailHeight * 3;

    private static readonly SKSamplingOptions SamplingOptions = new(
        filter: SKFilterMode.Linear,
        mipmap: SKMipmapMode.Linear
    );

    public static CardArtworkDescriptor Extract(SKBitmap source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Handle == IntPtr.Zero || source.Width <= 0 || source.Height <= 0)
        {
            throw new ArgumentException("Source bitmap is disposed or empty.", nameof(source));
        }

        using var rgba = EnsureRgba8888(source);
        var rgbThumbnail = ExtractRgbThumbnail(rgba);
        var horizontalDHash = ComputeHorizontalDHash(rgba);
        var verticalDHash = ComputeVerticalDHash(rgba);

        return new CardArtworkDescriptor(rgbThumbnail, horizontalDHash, verticalDHash);
    }

    /// <summary>
    /// Extracts a descriptor after cropping inward on each edge by <paramref name="innerCropRatio"/>.
    /// </summary>
    public static CardArtworkDescriptor ExtractCropped(SKBitmap source, double innerCropRatio)
    {
        ArgumentNullException.ThrowIfNull(source);
        using var cropped = CropInward(source, innerCropRatio);
        return Extract(cropped);
    }

    /// <summary>
    /// Computes combined border-invariant similarity score in range [0, 1].
    /// </summary>
    public static double ComputeSimilarity(CardArtworkDescriptor a, CardArtworkDescriptor b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);

        if (a.RgbThumbnail.Length != RgbByteLength || b.RgbThumbnail.Length != RgbByteLength)
        {
            throw new ArgumentException("Descriptor RGB thumbnail has an unexpected length.");
        }

        ReadOnlySpan<byte> spanA = a.RgbThumbnail;
        ReadOnlySpan<byte> spanB = b.RgbThumbnail;

        var n = spanA.Length;
        double sumA = 0;
        double sumB = 0;
        long absDiffSum = 0;

        for (var i = 0; i < n; i++)
        {
            int va = spanA[i];
            int vb = spanB[i];
            sumA += va;
            sumB += vb;
            absDiffSum += Math.Abs(va - vb);
        }

        var meanA = sumA / n;
        var meanB = sumB / n;

        double dot = 0;
        double normA = 0;
        double normB = 0;

        for (var i = 0; i < n; i++)
        {
            var da = spanA[i] - meanA;
            var db = spanB[i] - meanB;
            dot += da * db;
            normA += da * da;
            normB += db * db;
        }

        double pearsonSimilarity;
        if (normA < 1e-6 && normB < 1e-6)
        {
            // Both thumbnails are near-uniform solid colors; fall back to L1 similarity.
            pearsonSimilarity = 1.0 - (absDiffSum / (255.0 * n));
        }
        else if (normA < 1e-6 || normB < 1e-6)
        {
            pearsonSimilarity = 0.0;
        }
        else
        {
            pearsonSimilarity = Math.Clamp(dot / Math.Sqrt(normA * normB), 0.0, 1.0);
        }

        var l1Similarity = 1.0 - (absDiffSum / (255.0 * n));
        var hHashSimilarity = 1.0 - (BitOperations.PopCount(a.HorizontalDHash ^ b.HorizontalDHash) / 64.0);
        var vHashSimilarity = 1.0 - (BitOperations.PopCount(a.VerticalDHash ^ b.VerticalDHash) / 64.0);
        var gradientSimilarity = 0.5 * (hHashSimilarity + vHashSimilarity);

        return Math.Clamp(
            (0.45 * pearsonSimilarity) + (0.25 * l1Similarity) + (0.30 * gradientSimilarity),
            0.0,
            1.0
        );
    }

    internal static SKBitmap CropInward(SKBitmap source, double innerCropRatio)
    {
        var clampedRatio = Math.Clamp(innerCropRatio, 0.0, 0.40);
        var insetX = (int)Math.Round(source.Width * clampedRatio);
        var insetY = (int)Math.Round(source.Height * clampedRatio);

        var cropWidth = Math.Max(1, source.Width - (insetX * 2));
        var cropHeight = Math.Max(1, source.Height - (insetY * 2));

        var srcRect = SKRectI.Create(insetX, insetY, cropWidth, cropHeight);
        var dstInfo = new SKImageInfo(cropWidth, cropHeight, SKColorType.Rgba8888, SKAlphaType.Premul);
        var cropped = new SKBitmap(dstInfo);

        using var canvas = new SKCanvas(cropped);
        canvas.Clear(SKColors.Transparent);
        canvas.DrawBitmap(
            source,
            source: srcRect,
            dest: new SKRect(0, 0, cropWidth, cropHeight),
            sampling: SamplingOptions
        );

        return cropped;
    }

    private static SKBitmap EnsureRgba8888(SKBitmap source)
    {
        if (source.ColorType == SKColorType.Rgba8888)
        {
            return source.Copy()
                ?? throw new InvalidOperationException("Failed to copy bitmap for descriptor extraction.");
        }

        var info = new SKImageInfo(source.Width, source.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        var converted = new SKBitmap(info);
        using var canvas = new SKCanvas(converted);
        canvas.DrawBitmap(source, 0f, 0f, SamplingOptions);
        return converted;
    }

    private static byte[] ExtractRgbThumbnail(SKBitmap rgbaSource)
    {
        var targetInfo = new SKImageInfo(ThumbnailWidth, ThumbnailHeight, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var resized = rgbaSource.Resize(targetInfo, SamplingOptions)
            ?? throw new InvalidOperationException("Failed to resize card bitmap for RGB thumbnail.");

        var pixels = resized.GetPixelSpan();
        var rgb = new byte[RgbByteLength];
        var pixelCount = ThumbnailWidth * ThumbnailHeight;

        for (var i = 0; i < pixelCount; i++)
        {
            var srcOffset = i * 4;
            var dstOffset = i * 3;
            rgb[dstOffset] = pixels[srcOffset];
            rgb[dstOffset + 1] = pixels[srcOffset + 1];
            rgb[dstOffset + 2] = pixels[srcOffset + 2];
        }

        return rgb;
    }

    private static ulong ComputeHorizontalDHash(SKBitmap rgbaSource)
    {
        const int width = 9;
        const int height = 8;

        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var resized = rgbaSource.Resize(info, SamplingOptions)
            ?? throw new InvalidOperationException("Failed to resize card bitmap for horizontal dHash.");

        var pixels = resized.GetPixelSpan();
        ulong hash = 0;
        var bit = 0;

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width - 1; x++)
            {
                var left = ComputeLuma(pixels, ((y * width) + x) * 4);
                var right = ComputeLuma(pixels, ((y * width) + x + 1) * 4);
                if (left > right)
                {
                    hash |= 1UL << bit;
                }

                bit++;
            }
        }

        return hash;
    }

    private static ulong ComputeVerticalDHash(SKBitmap rgbaSource)
    {
        const int width = 8;
        const int height = 9;

        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var resized = rgbaSource.Resize(info, SamplingOptions)
            ?? throw new InvalidOperationException("Failed to resize card bitmap for vertical dHash.");

        var pixels = resized.GetPixelSpan();
        ulong hash = 0;
        var bit = 0;

        for (var y = 0; y < height - 1; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var top = ComputeLuma(pixels, ((y * width) + x) * 4);
                var bottom = ComputeLuma(pixels, (((y + 1) * width) + x) * 4);
                if (top > bottom)
                {
                    hash |= 1UL << bit;
                }

                bit++;
            }
        }

        return hash;
    }

    private static int ComputeLuma(ReadOnlySpan<byte> rgbaPixels, int offset)
    {
        // Integer BT.601 luminance approximation to avoid floating-point work in the inner loop.
        return (77 * rgbaPixels[offset]) + (150 * rgbaPixels[offset + 1]) + (29 * rgbaPixels[offset + 2]);
    }
}
