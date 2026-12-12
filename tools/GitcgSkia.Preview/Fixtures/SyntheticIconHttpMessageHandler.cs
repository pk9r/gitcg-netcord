using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using SkiaSharp;

namespace GitcgSkia.Preview.Fixtures;

/// <summary>
/// Deterministic offline <see cref="HttpMessageHandler"/> that synthesizes distinct card artwork
/// PNGs based on request URI hints (element, card type, size, and failure simulation tokens).
/// </summary>
public sealed class SyntheticIconHttpMessageHandler : HttpMessageHandler
{
    private readonly ConcurrentDictionary<string, byte[]> _encodedCache = new(StringComparer.Ordinal);

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var uriText = request.RequestUri?.AbsoluteUri ?? string.Empty;

        if (uriText.Contains("broken", StringComparison.OrdinalIgnoreCase) ||
            uriText.Contains("fail", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }

        if (uriText.Contains("corrupt", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent([1, 2, 3, 4])
            });
        }

        var pngBytes = _encodedCache.GetOrAdd(uriText, CreateDeterministicPng);

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(pngBytes)
        });
    }

    private static byte[] CreateDeterministicPng(string uriText)
    {
        var isSquareAvatar =
            uriText.Contains("_small", StringComparison.OrdinalIgnoreCase) ||
            uriText.Contains("/char/", StringComparison.OrdinalIgnoreCase);

        var width = isSquareAvatar ? 128 : 210;
        var height = isSquareAvatar ? 128 : 360;

        var (primary, secondary) = ResolvePalette(uriText);
        var label = ExtractLabel(uriText);

        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);

        DrawBackground(canvas, width, height, primary, secondary);
        DrawDiagonalStripe(canvas, width, height);
        DrawFrameAndEmblem(canvas, width, height, isSquareAvatar);
        DrawLabelBanner(canvas, width, height, isSquareAvatar, label);

        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static void DrawBackground(SKCanvas canvas, int width, int height, SKColor primary, SKColor secondary)
    {
        using var bgShader = SKShader.CreateLinearGradient(
            new SKPoint(0, 0),
            new SKPoint(width, height),
            [primary, secondary],
            [0f, 1f],
            SKShaderTileMode.Clamp);
        using var bgPaint = new SKPaint { IsAntialias = true, Shader = bgShader };
        canvas.DrawRect(0, 0, width, height, bgPaint);
    }

    private static void DrawDiagonalStripe(SKCanvas canvas, int width, int height)
    {
        using var stripePaint = new SKPaint
        {
            IsAntialias = true,
            Color = SKColors.White.WithAlpha(36)
        };
        var pathBuilder = new SKPathBuilder();
        pathBuilder.MoveTo(0, height * 0.35f);
        pathBuilder.LineTo(width, height * 0.18f);
        pathBuilder.LineTo(width, height * 0.42f);
        pathBuilder.LineTo(0, height * 0.59f);
        pathBuilder.Close();
        using var path = pathBuilder.Detach();
        canvas.DrawPath(path, stripePaint);
    }

    private static void DrawFrameAndEmblem(SKCanvas canvas, int width, int height, bool isSquareAvatar)
    {
        using (var framePaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = isSquareAvatar ? 4f : 6f,
            Color = SKColors.White.WithAlpha(160)
        })
        {
            var inset = isSquareAvatar ? 6f : 10f;
            canvas.DrawRoundRect(
                new SKRoundRect(new SKRect(inset, inset, width - inset, height - inset), 12f, 12f),
                framePaint);
        }

        var center = new SKPoint(width / 2f, height / 2f);
        var radius = isSquareAvatar ? 28f : 48f;
        using var emblemFill = new SKPaint { IsAntialias = true, Color = SKColors.Black.WithAlpha(85) };
        using var emblemStroke = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 3f,
            Color = SKColors.White.WithAlpha(210)
        };
        canvas.DrawCircle(center, radius, emblemFill);
        canvas.DrawCircle(center, radius, emblemStroke);
    }

    private static void DrawLabelBanner(SKCanvas canvas, int width, int height, bool isSquareAvatar, string label)
    {
        using var typeface = LoadRobotoBoldSync();
        using var font = new SKFont(typeface, isSquareAvatar ? 16f : 22f);
        using var textBgPaint = new SKPaint { IsAntialias = true, Color = SKColors.Black.WithAlpha(140) };
        using var textPaint = new SKPaint { IsAntialias = true, Color = SKColors.White };

        var bannerTop = isSquareAvatar ? height - 34f : height * 0.38f;
        var bannerHeight = isSquareAvatar ? 26f : 38f;
        canvas.DrawRect(8f, bannerTop, width - 16f, bannerHeight, textBgPaint);

        var baselineY = bannerTop + (bannerHeight / 2f) + (isSquareAvatar ? 5.5f : 7.5f);
        canvas.DrawText(label, width / 2f, baselineY, SKTextAlign.Center, font, textPaint);
    }

    private static SKTypeface LoadRobotoBoldSync()
    {
        using var stream =
            SkAssetsUtils.Assembly.GetManifestResourceStream(SkAssetsUtils.RobotoBoldFontPath) ??
            throw new InvalidOperationException($"Embedded font resource '{SkAssetsUtils.RobotoBoldFontPath}' not found.");
        return SKTypeface.FromStream(stream);
    }

    private static (SKColor Primary, SKColor Secondary) ResolvePalette(string uriText)
    {
        if (uriText.Contains("pyro", StringComparison.OrdinalIgnoreCase))
            return (new SKColor(0xD8, 0x43, 0x2E), new SKColor(0x6B, 0x16, 0x12));
        if (uriText.Contains("hydro", StringComparison.OrdinalIgnoreCase))
            return (new SKColor(0x1E, 0x88, 0xE5), new SKColor(0x0D, 0x3B, 0x66));
        if (uriText.Contains("electro", StringComparison.OrdinalIgnoreCase))
            return (new SKColor(0x8E, 0x44, 0xAD), new SKColor(0x3B, 0x18, 0x5F));
        if (uriText.Contains("cryo", StringComparison.OrdinalIgnoreCase))
            return (new SKColor(0x4D, 0xD0, 0xE1), new SKColor(0x15, 0x5E, 0x75));
        if (uriText.Contains("dendro", StringComparison.OrdinalIgnoreCase))
            return (new SKColor(0x55, 0x8B, 0x2F), new SKColor(0x1B, 0x43, 0x32));
        if (uriText.Contains("anemo", StringComparison.OrdinalIgnoreCase))
            return (new SKColor(0x26, 0xA6, 0x9A), new SKColor(0x0E, 0x4D, 0x4B));
        if (uriText.Contains("geo", StringComparison.OrdinalIgnoreCase))
            return (new SKColor(0xF9, 0xA8, 0x25), new SKColor(0x6D, 0x4C, 0x1D));
        if (uriText.Contains("arcane", StringComparison.OrdinalIgnoreCase))
            return (new SKColor(0xAB, 0x47, 0xBC), new SKColor(0x31, 0x1B, 0x92));

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(uriText));
        var r1 = (byte)(60 + (hash[0] % 140));
        var g1 = (byte)(60 + (hash[1] % 140));
        var b1 = (byte)(60 + (hash[2] % 140));
        return (
            new SKColor(r1, g1, b1),
            new SKColor((byte)(r1 / 2), (byte)(g1 / 2), (byte)(b1 / 2))
        );
    }

    private static string ExtractLabel(string uriText)
    {
        if (!Uri.TryCreate(uriText, UriKind.Absolute, out var uri))
        {
            return "CARD";
        }

        var fileName = Path.GetFileNameWithoutExtension(uri.AbsolutePath);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return "CARD";
        }

        var cleaned = fileName
            .Replace("_small", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace('_', ' ')
            .Trim()
            .ToUpperInvariant();

        return cleaned.Length <= 12 ? cleaned : cleaned[..12];
    }
}
