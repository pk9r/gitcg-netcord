using System.Runtime.CompilerServices;
using SkiaSharp;
using Xunit.Sdk;

namespace GitcgSkia.Tests;

public sealed record VisualDiffResult(
    bool IsMatch,
    bool DimensionsMatch,
    int ExpectedWidth,
    int ExpectedHeight,
    int ActualWidth,
    int ActualHeight,
    int ChangedPixels,
    int TotalPixels,
    double ChangedRatio,
    int MaxChannelDelta,
    string? FailureMessage
);

public static class VisualRegressionAssert
{
    public const int DefaultPerChannelTolerance = 20;
    public const double DefaultMaxChangedPixelRatio = 0.008; // 0.8%
    public const int DefaultNeighborhoodRadius = 2;

    public static async Task AssertMatchesGoldenAsync(
        string scenarioName,
        Stream renderedPngStream,
        int perChannelTolerance = DefaultPerChannelTolerance,
        double maxChangedPixelRatio = DefaultMaxChangedPixelRatio,
        int neighborhoodRadius = DefaultNeighborhoodRadius,
        [CallerFilePath] string callerFilePath = ""
    )
    {
        using var ms = new MemoryStream();
        await renderedPngStream.CopyToAsync(ms);
        var actualBytes = ms.ToArray();

        var testProjectDir = FindTestProjectDirectory(callerFilePath);
        var goldenPath = Path.Combine(testProjectDir, "GoldenImages", $"{scenarioName}.png");

        var updateFlag = Environment.GetEnvironmentVariable("UPDATE_GOLDEN_IMAGES");
        if (string.Equals(updateFlag, "1", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(updateFlag, "true", StringComparison.OrdinalIgnoreCase))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(goldenPath)!);
            await File.WriteAllBytesAsync(goldenPath, actualBytes);
            return;
        }

        if (!File.Exists(goldenPath))
        {
            var diffDir = FindVisualDiffDirectory(testProjectDir);
            Directory.CreateDirectory(diffDir);
            var actualOut = Path.Combine(diffDir, $"{scenarioName}.actual.png");
            await File.WriteAllBytesAsync(actualOut, actualBytes);

            throw new XunitException(
                $"Golden baseline image not found at '{goldenPath}'. " +
                $"Actual image saved to '{actualOut}'. Run with UPDATE_GOLDEN_IMAGES=1 to create baselines.");
        }

        var expectedBytes = await File.ReadAllBytesAsync(goldenPath);
        var diffDirectory = FindVisualDiffDirectory(testProjectDir);

        var result = CompareImages(
            scenarioName: scenarioName,
            expectedPngBytes: expectedBytes,
            actualPngBytes: actualBytes,
            perChannelTolerance: perChannelTolerance,
            maxChangedPixelRatio: maxChangedPixelRatio,
            neighborhoodRadius: neighborhoodRadius,
            diagnosticOutputDirectory: diffDirectory);

        if (!result.IsMatch)
        {
            throw new XunitException(result.FailureMessage ?? $"Visual regression mismatch for '{scenarioName}'.");
        }
    }

    public static VisualDiffResult CompareImages(
        string scenarioName,
        byte[] expectedPngBytes,
        byte[] actualPngBytes,
        int perChannelTolerance = DefaultPerChannelTolerance,
        double maxChangedPixelRatio = DefaultMaxChangedPixelRatio,
        int neighborhoodRadius = DefaultNeighborhoodRadius,
        string? diagnosticOutputDirectory = null
    )
    {
        using var rawExpected = SKBitmap.Decode(expectedPngBytes)
            ?? throw new InvalidOperationException($"Failed to decode expected PNG for '{scenarioName}'.");
        using var rawActual = SKBitmap.Decode(actualPngBytes)
            ?? throw new InvalidOperationException($"Failed to decode actual PNG for '{scenarioName}'.");

        if (rawExpected.Width != rawActual.Width || rawExpected.Height != rawActual.Height)
        {
            return CreateDimensionMismatchResult(
                scenarioName, rawExpected, rawActual, actualPngBytes, diagnosticOutputDirectory);
        }

        using var expected = NormalizeRgba(rawExpected);
        using var actual = NormalizeRgba(rawActual);

        var (changedPixels, totalPixels, maxDelta, diffRgba) = ComputePixelDiff(
            expected.GetPixelSpan(),
            actual.GetPixelSpan(),
            expected.Width,
            expected.Height,
            perChannelTolerance,
            neighborhoodRadius,
            captureDiffPixels: diagnosticOutputDirectory is not null);

        var changedRatio = totalPixels == 0 ? 0.0 : (double)changedPixels / totalPixels;
        var isMatch = changedRatio <= maxChangedPixelRatio;

        string? failureMessage = null;
        if (!isMatch)
        {
            failureMessage = WriteFailureDiagnosticsIfConfigured(
                scenarioName,
                expected.Width,
                expected.Height,
                changedPixels,
                totalPixels,
                changedRatio,
                maxChangedPixelRatio,
                maxDelta,
                perChannelTolerance,
                actualPngBytes,
                diffRgba,
                diagnosticOutputDirectory);
        }

        return new VisualDiffResult(
            IsMatch: isMatch,
            DimensionsMatch: true,
            ExpectedWidth: expected.Width,
            ExpectedHeight: expected.Height,
            ActualWidth: actual.Width,
            ActualHeight: actual.Height,
            ChangedPixels: changedPixels,
            TotalPixels: totalPixels,
            ChangedRatio: changedRatio,
            MaxChannelDelta: maxDelta,
            FailureMessage: failureMessage);
    }

    private static VisualDiffResult CreateDimensionMismatchResult(
        string scenarioName,
        SKBitmap rawExpected,
        SKBitmap rawActual,
        byte[] actualPngBytes,
        string? diagnosticOutputDirectory
    )
    {
        if (diagnosticOutputDirectory is not null)
        {
            Directory.CreateDirectory(diagnosticOutputDirectory);
            File.WriteAllBytes(Path.Combine(diagnosticOutputDirectory, $"{scenarioName}.actual.png"), actualPngBytes);
        }

        var dimMsg =
            $"Visual regression dimension mismatch for '{scenarioName}': " +
            $"expected {rawExpected.Width}x{rawExpected.Height}, got {rawActual.Width}x{rawActual.Height}.";

        return new VisualDiffResult(
            IsMatch: false,
            DimensionsMatch: false,
            ExpectedWidth: rawExpected.Width,
            ExpectedHeight: rawExpected.Height,
            ActualWidth: rawActual.Width,
            ActualHeight: rawActual.Height,
            ChangedPixels: rawActual.Width * rawActual.Height,
            TotalPixels: rawActual.Width * rawActual.Height,
            ChangedRatio: 1.0,
            MaxChannelDelta: 255,
            FailureMessage: dimMsg);
    }

    private static (int ChangedPixels, int TotalPixels, int MaxDelta, byte[]? DiffRgba) ComputePixelDiff(
        ReadOnlySpan<byte> expectedSpan,
        ReadOnlySpan<byte> actualSpan,
        int width,
        int height,
        int perChannelTolerance,
        int neighborhoodRadius,
        bool captureDiffPixels
    )
    {
        var totalPixels = width * height;
        var changedPixels = 0;
        var maxDelta = 0;
        var diffRgba = captureDiffPixels ? new byte[totalPixels * 4] : null;

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var i = (y * width) + x;
                var offset = i * 4;
                var pixelMaxDelta = PixelMaxDelta(expectedSpan, offset, actualSpan, offset);
                if (pixelMaxDelta > maxDelta)
                {
                    maxDelta = pixelMaxDelta;
                }

                var isChanged = pixelMaxDelta > perChannelTolerance &&
                                !HasMatchingNeighbor(expectedSpan, actualSpan, width, height, x, y, perChannelTolerance, neighborhoodRadius);

                if (isChanged)
                {
                    changedPixels++;
                }

                if (diffRgba is not null)
                {
                    WriteDiffPixel(diffRgba, actualSpan, offset, isChanged);
                }
            }
        }

        return (changedPixels, totalPixels, maxDelta, diffRgba);
    }

    private static int PixelMaxDelta(ReadOnlySpan<byte> spanA, int offsetA, ReadOnlySpan<byte> spanB, int offsetB)
        => Math.Max(
            Math.Max(Math.Abs(spanA[offsetA] - spanB[offsetB]),
                     Math.Abs(spanA[offsetA + 1] - spanB[offsetB + 1])),
            Math.Max(Math.Abs(spanA[offsetA + 2] - spanB[offsetB + 2]),
                     Math.Abs(spanA[offsetA + 3] - spanB[offsetB + 3])));

    private static bool HasMatchingNeighbor(
        ReadOnlySpan<byte> expectedSpan,
        ReadOnlySpan<byte> actualSpan,
        int width,
        int height,
        int x,
        int y,
        int perChannelTolerance,
        int radius
    )
    {
        if (radius <= 0)
        {
            return false;
        }

        var actualOffset = ((y * width) + x) * 4;
        var minY = Math.Max(0, y - radius);
        var maxY = Math.Min(height - 1, y + radius);
        var minX = Math.Max(0, x - radius);
        var maxX = Math.Min(width - 1, x + radius);

        for (var ny = minY; ny <= maxY; ny++)
        {
            var rowOffset = ny * width;
            for (var nx = minX; nx <= maxX; nx++)
            {
                var expectedOffset = (rowOffset + nx) * 4;
                if (PixelMaxDelta(expectedSpan, expectedOffset, actualSpan, actualOffset) <= perChannelTolerance)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void WriteDiffPixel(byte[] diffRgba, ReadOnlySpan<byte> actualSpan, int offset, bool isChanged)
    {
        if (isChanged)
        {
            diffRgba[offset] = 255;
            diffRgba[offset + 1] = 0;
            diffRgba[offset + 2] = 255;
            diffRgba[offset + 3] = 255;
            return;
        }

        diffRgba[offset] = (byte)(actualSpan[offset] / 3);
        diffRgba[offset + 1] = (byte)(actualSpan[offset + 1] / 3);
        diffRgba[offset + 2] = (byte)(actualSpan[offset + 2] / 3);
        diffRgba[offset + 3] = actualSpan[offset + 3];
    }

    private static string WriteFailureDiagnosticsIfConfigured(
        string scenarioName,
        int width,
        int height,
        int changedPixels,
        int totalPixels,
        double changedRatio,
        double maxChangedPixelRatio,
        int maxDelta,
        int perChannelTolerance,
        byte[] actualPngBytes,
        byte[]? diffRgba,
        string? diagnosticOutputDirectory
    )
    {
        if (diagnosticOutputDirectory is null || diffRgba is null)
        {
            return $"Visual regression mismatch for '{scenarioName}'.";
        }

        Directory.CreateDirectory(diagnosticOutputDirectory);
        var actualPath = Path.Combine(diagnosticOutputDirectory, $"{scenarioName}.actual.png");
        var diffPath = Path.Combine(diagnosticOutputDirectory, $"{scenarioName}.diff.png");

        File.WriteAllBytes(actualPath, actualPngBytes);
        WriteRgbaPng(diffPath, width, height, diffRgba);

        return
            $"Visual regression mismatch for '{scenarioName}': {changedPixels}/{totalPixels} pixels changed " +
            $"({changedRatio:P3} > {maxChangedPixelRatio:P3}, max channel delta {maxDelta} > tolerance {perChannelTolerance}). " +
            $"Diagnostics saved to '{actualPath}' and '{diffPath}'.";
    }

    private static SKBitmap NormalizeRgba(SKBitmap source)
    {
        var target = new SKBitmap(source.Width, source.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(target);
        canvas.Clear(SKColors.Transparent);
        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, 0, 0, SKSamplingOptions.Default);
        return target;
    }

    private static void WriteRgbaPng(string path, int width, int height, byte[] rgbaBytes)
    {
        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        System.Runtime.InteropServices.Marshal.Copy(rgbaBytes, 0, bitmap.GetPixels(), rgbaBytes.Length);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        using var fs = File.Create(path);
        data.SaveTo(fs);
    }

    private static string FindTestProjectDirectory(string callerFilePath)
    {
        if (!string.IsNullOrWhiteSpace(callerFilePath))
        {
            var dir = Path.GetDirectoryName(callerFilePath);
            while (dir is not null)
            {
                if (File.Exists(Path.Combine(dir, "GitcgSkia.Tests.csproj")))
                {
                    return dir;
                }

                dir = Directory.GetParent(dir)?.FullName;
            }
        }

        var baseDir = AppContext.BaseDirectory;
        var current = new DirectoryInfo(baseDir);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "tests", "GitcgSkia.Tests");
            if (File.Exists(Path.Combine(candidate, "GitcgSkia.Tests.csproj")))
            {
                return candidate;
            }

            current = current.Parent;
        }

        return Directory.GetCurrentDirectory();
    }

    private static string FindVisualDiffDirectory(string testProjectDir)
    {
        var current = new DirectoryInfo(testProjectDir);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "GitcgNetCord.slnx")))
            {
                return Path.Combine(current.FullName, "TestResults", "visual-diffs");
            }

            current = current.Parent;
        }

        return Path.Combine(testProjectDir, "TestResults", "visual-diffs");
    }
}
