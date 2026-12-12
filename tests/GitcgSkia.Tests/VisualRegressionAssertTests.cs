using SkiaSharp;
using Xunit;

namespace GitcgSkia.Tests;

public class VisualRegressionAssertTests
{
    private static byte[] CreateSolidPng(int width, int height, SKColor color, Action<SKCanvas>? extraDraw = null)
    {
        using var bmp = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(color);
        extraDraw?.Invoke(canvas);
        using var data = bmp.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    [Fact]
    public void CompareImages_WithinTolerance_Passes()
    {
        var expected = CreateSolidPng(40, 40, new SKColor(100, 120, 140, 255));
        var actual = CreateSolidPng(40, 40, new SKColor(103, 122, 138, 255));

        var result = VisualRegressionAssert.CompareImages("within-tol", expected, actual);

        Assert.True(result.IsMatch);
        Assert.True(result.DimensionsMatch);
        Assert.Equal(0, result.ChangedPixels);
    }

    [Fact]
    public void CompareImages_ExceedingThreshold_FailsAndWritesActualAndDiffPngs()
    {
        var diffDir = Path.Combine(Path.GetTempPath(), $"gitcg-diff-test-{Guid.NewGuid():N}");
        try
        {
            var expected = CreateSolidPng(40, 40, SKColors.Navy);
            var actual = CreateSolidPng(40, 40, SKColors.Navy, canvas =>
            {
                using var paint = new SKPaint { Color = SKColors.OrangeRed };
                canvas.DrawRect(5, 5, 20, 20, paint);
            });

            var result = VisualRegressionAssert.CompareImages(
                "mismatch-box",
                expected,
                actual,
                diagnosticOutputDirectory: diffDir);

            Assert.False(result.IsMatch);
            Assert.True(result.DimensionsMatch);
            Assert.True(result.ChangedPixels > 0);
            Assert.True(File.Exists(Path.Combine(diffDir, "mismatch-box.actual.png")));
            Assert.True(File.Exists(Path.Combine(diffDir, "mismatch-box.diff.png")));
        }
        finally
        {
            if (Directory.Exists(diffDir))
            {
                Directory.Delete(diffDir, recursive: true);
            }
        }
    }

    [Fact]
    public void CompareImages_DimensionMismatch_FailsAndWritesActualPng()
    {
        var diffDir = Path.Combine(Path.GetTempPath(), $"gitcg-dim-test-{Guid.NewGuid():N}");
        try
        {
            var expected = CreateSolidPng(40, 40, SKColors.Teal);
            var actual = CreateSolidPng(42, 40, SKColors.Teal);

            var result = VisualRegressionAssert.CompareImages(
                "dim-mismatch",
                expected,
                actual,
                diagnosticOutputDirectory: diffDir);

            Assert.False(result.IsMatch);
            Assert.False(result.DimensionsMatch);
            Assert.True(File.Exists(Path.Combine(diffDir, "dim-mismatch.actual.png")));
        }
        finally
        {
            if (Directory.Exists(diffDir))
            {
                Directory.Delete(diffDir, recursive: true);
            }
        }
    }
}
