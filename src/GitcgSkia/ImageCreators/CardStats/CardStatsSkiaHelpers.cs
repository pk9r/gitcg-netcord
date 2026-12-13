using System.Globalization;
using GitcgSharp.Shared.ImageCreators.CardStats.Abstractions;
using SkiaSharp;

namespace GitcgSkia.ImageCreators.CardStats;

internal static class CardStatsPalette
{
    public static readonly SKColor Background = SKColor.Parse("#131520");
    public static readonly SKColor Surface = SKColor.Parse("#1D2030");
    public static readonly SKColor SurfaceElevated = SKColor.Parse("#25293E");
    public static readonly SKColor Border = SKColor.Parse("#313654");
    public static readonly SKColor Track = SKColor.Parse("#2A2E45");
    public static readonly SKColor GridLine = SKColor.Parse("#2C314A");

    public static readonly SKColor TextPrimary = SKColor.Parse("#F4F6FB");
    public static readonly SKColor TextSecondary = SKColor.Parse("#A3ABC2");
    public static readonly SKColor TextMuted = SKColor.Parse("#7B849E");

    public static readonly SKColor AccentPurple = SKColor.Parse("#8B5CF6");
    public static readonly SKColor AccentPurpleLight = SKColor.Parse("#A78BFA");
    public static readonly SKColor WinGreen = SKColor.Parse("#34D399");
    public static readonly SKColor LossCoral = SKColor.Parse("#F87171");
    public static readonly SKColor UsageBlue = SKColor.Parse("#38BDF8");
    public static readonly SKColor ActionAmber = SKColor.Parse("#FBBF24");
    public static readonly SKColor ReferenceGold = SKColor.Parse("#F59E0B");
}

internal sealed class LoadedCardIcons : IDisposable
{
    private readonly Dictionary<string, SKBitmap?> _byUrl;

    public LoadedCardIcons(Dictionary<string, SKBitmap?> byUrl)
    {
        _byUrl = byUrl;
    }

    public SKBitmap? GetIcon(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        return _byUrl.TryGetValue(url, out var bitmap) ? bitmap : null;
    }

    public void Dispose()
    {
        foreach (var bitmap in _byUrl.Values)
        {
            bitmap?.Dispose();
        }
        _byUrl.Clear();
    }
}

internal static class CardStatsSkiaHelpers
{
    public const int CanvasWidth = 1200;
    public const int OuterPadding = 28;
    public const int PanelGap = 20;
    public const int InnerPadding = 20;
    public const float HeaderHeight = 160f;

    public static readonly SKSamplingOptions CrispSamplingOptions = Utils.DefaultSamplingOptions;

    public static SKFont CreateCrispFont(SKTypeface typeface, float size) => new(typeface, size)
    {
        Subpixel = true,
        Edging = SKFontEdging.SubpixelAntialias,
        Hinting = SKFontHinting.Full
    };

    public static string FormatWinRate(float winRate)
        => winRate.ToString("0.00%", CultureInfo.InvariantCulture);

    public static string FormatShortWinRate(float winRate)
        => winRate.ToString("0.0%", CultureInfo.InvariantCulture);

    public static Task<LoadedCardIcons> LoadDistinctIconsAsync(
        ImageCacheService imageCacheService,
        IEnumerable<CardStatRenderItem> items,
        CancellationToken cancellationToken = default
    ) => LoadDistinctIconsAsync(imageCacheService, items.Select(x => x.IconUrl), cancellationToken);

    public static async Task<LoadedCardIcons> LoadDistinctIconsAsync(
        ImageCacheService imageCacheService,
        IEnumerable<string> iconUrls,
        CancellationToken cancellationToken = default
    )
    {
        var distinctUrls = iconUrls
            .Where(url => !string.IsNullOrWhiteSpace(url))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (distinctUrls.Length == 0)
        {
            return new LoadedCardIcons(new Dictionary<string, SKBitmap?>(StringComparer.Ordinal));
        }

        var tasks = distinctUrls
            .Select(async url => (Url: url, Bitmap: await TryLoadIconAsync(imageCacheService, url, cancellationToken)))
            .ToArray();

        var results = await Task.WhenAll(tasks);
        var map = new Dictionary<string, SKBitmap?>(results.Length, StringComparer.Ordinal);
        foreach (var (url, bitmap) in results)
        {
            map[url] = bitmap;
        }

        return new LoadedCardIcons(map);
    }

    private static async Task<SKBitmap?> TryLoadIconAsync(
        ImageCacheService imageCacheService,
        string url,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var bitmap = await imageCacheService.LoadHttpImageAsync(url);
            if (bitmap is null || bitmap.Handle == IntPtr.Zero || bitmap.Width <= 0 || bitmap.Height <= 0)
            {
                bitmap?.Dispose();
                return null;
            }

            return bitmap;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    public static void DrawRoundedPanel(
        SKCanvas canvas,
        SKRect rect,
        float cornerRadius,
        SKColor fillColor,
        SKColor? borderColor = null,
        float borderWidth = 1.5f
    )
    {
        using var fillPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = fillColor
        };
        canvas.DrawRoundRect(rect, cornerRadius, cornerRadius, fillPaint);

        if (borderColor.HasValue)
        {
            using var strokePaint = new SKPaint
            {
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = borderWidth,
                Color = borderColor.Value
            };
            canvas.DrawRoundRect(rect, cornerRadius, cornerRadius, strokePaint);
        }
    }

    public static void DrawCardIconOrPlaceholder(
        SKCanvas canvas,
        SKBitmap? bitmap,
        string cardName,
        SKRect destRect,
        float cornerRadius,
        bool circular,
        SKTypeface boldTypeface
    )
        => DrawCardIconOrPlaceholder(
            canvas,
            bitmap,
            cardName,
            destRect,
            cornerRadius,
            circular,
            new SkTypefaceBundle(boldTypeface, boldTypeface)
        );

    public static void DrawCardIconOrPlaceholder(
        SKCanvas canvas,
        SKBitmap? bitmap,
        string cardName,
        SKRect destRect,
        float cornerRadius,
        bool circular,
        SkTypefaceBundle typefaces
    )
    {
        using var bgPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = CardStatsPalette.SurfaceElevated
        };

        using var borderPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.5f,
            Color = CardStatsPalette.Border
        };

        var snappedDest = new SKRect(
            MathF.Round(destRect.Left),
            MathF.Round(destRect.Top),
            MathF.Round(destRect.Right),
            MathF.Round(destRect.Bottom)
        );

        if (circular)
        {
            var cx = snappedDest.MidX;
            var cy = snappedDest.MidY;
            var radius = Math.Min(snappedDest.Width, snappedDest.Height) / 2f;

            canvas.DrawCircle(cx, cy, radius, bgPaint);

            if (bitmap != null)
            {
                using var pathBuilder = new SKPathBuilder();
                pathBuilder.AddCircle(cx, cy, radius);
                using var clipPath = pathBuilder.Detach();
                canvas.Save();
                canvas.ClipPath(clipPath, SKClipOperation.Intersect, antialias: true);
                DrawResizedCoverBitmap(canvas, bitmap, snappedDest);
                canvas.Restore();
            }
            else
            {
                DrawPlaceholderInitials(canvas, cardName, snappedDest, typefaces);
            }

            canvas.DrawCircle(cx, cy, radius, borderPaint);
            return;
        }

        canvas.DrawRoundRect(snappedDest, cornerRadius, cornerRadius, bgPaint);

        if (bitmap != null)
        {
            using var roundRect = new SKRoundRect(snappedDest, cornerRadius, cornerRadius);
            canvas.Save();
            canvas.ClipRoundRect(roundRect, SKClipOperation.Intersect, antialias: true);
            DrawResizedCoverBitmap(canvas, bitmap, snappedDest);
            canvas.Restore();
        }
        else
        {
            DrawPlaceholderInitials(canvas, cardName, snappedDest, typefaces);
        }

        canvas.DrawRoundRect(snappedDest, cornerRadius, cornerRadius, borderPaint);
    }

    private static void DrawResizedCoverBitmap(
        SKCanvas canvas,
        SKBitmap source,
        SKRect snappedDest
    )
    {
        var targetWidth = Math.Max(1, (int)MathF.Round(snappedDest.Width));
        var targetHeight = Math.Max(1, (int)MathF.Round(snappedDest.Height));
        var sourceRect = ComputeCoverSourceRect(source.Width, source.Height, targetWidth, targetHeight);

        var cropRectI = new SKRectI(
            Math.Clamp((int)MathF.Floor(sourceRect.Left), 0, Math.Max(0, source.Width - 1)),
            Math.Clamp((int)MathF.Floor(sourceRect.Top), 0, Math.Max(0, source.Height - 1)),
            Math.Clamp((int)MathF.Ceiling(sourceRect.Right), 1, source.Width),
            Math.Clamp((int)MathF.Ceiling(sourceRect.Bottom), 1, source.Height)
        );

        using var imgPaint = new SKPaint { IsAntialias = true };

        if (cropRectI.Width > 0 && cropRectI.Height > 0)
        {
            using var cropped = new SKBitmap(cropRectI.Width, cropRectI.Height, source.ColorType, source.AlphaType);
            if (source.ExtractSubset(cropped, cropRectI))
            {
                using var resized = cropped.Resize(new SKSizeI(targetWidth, targetHeight), CrispSamplingOptions);
                if (resized != null)
                {
                    canvas.DrawBitmap(resized, snappedDest.Left, snappedDest.Top, CrispSamplingOptions, imgPaint);
                    return;
                }
            }
        }

        canvas.DrawBitmap(source, sourceRect, snappedDest, CrispSamplingOptions, imgPaint);
    }

    internal static SKRect ComputeCoverSourceRect(
        int srcWidth,
        int srcHeight,
        float destWidth,
        float destHeight
    )
    {
        if (srcWidth <= 0 || srcHeight <= 0 || destWidth <= 0 || destHeight <= 0)
            return new SKRect(0, 0, Math.Max(1, srcWidth), Math.Max(1, srcHeight));

        var srcAspect = (float)srcWidth / srcHeight;
        var destAspect = destWidth / destHeight;
        if (Math.Abs(srcAspect - destAspect) < 0.001f)
            return new SKRect(0, 0, srcWidth, srcHeight);

        if (srcAspect > destAspect)
        {
            var cropWidth = srcHeight * destAspect;
            var left = (srcWidth - cropWidth) / 2f;
            return new SKRect(left, 0, left + cropWidth, srcHeight);
        }

        var cropHeight = srcWidth / destAspect;
        var top = Math.Min((srcHeight - cropHeight) * 0.2f, srcHeight - cropHeight);
        return new SKRect(0, top, srcWidth, top + cropHeight);
    }

    private static void DrawPlaceholderInitials(
        SKCanvas canvas,
        string name,
        SKRect destRect,
        SkTypefaceBundle typefaces
    )
    {
        var initials = ExtractInitials(name);
        var fontSize = Math.Max(10f, destRect.Height * 0.38f);
        using var font = new SKFont(typefaces.Bold, fontSize);
        using var textPaint = new SKPaint
        {
            IsAntialias = true,
            Color = CardStatsPalette.AccentPurpleLight
        };

        font.GetFontMetrics(out var metrics);
        var baselineY = destRect.MidY - ((metrics.Ascent + metrics.Descent) / 2f);
        SkTextFallback.DrawText(canvas, initials, new SKPoint(destRect.MidX, baselineY), SKTextAlign.Center, font, textPaint, typefaces.FallbackFonts);
    }

    private static string ExtractInitials(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "?";

        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var firstRune = parts[0].EnumerateRunes().FirstOrDefault();
        if (firstRune.Value == 0)
            return "?";

        if (parts.Length >= 2)
        {
            var secondRune = parts[1].EnumerateRunes().FirstOrDefault();
            if (secondRune.Value != 0)
                return $"{System.Text.Rune.ToUpperInvariant(firstRune)}{System.Text.Rune.ToUpperInvariant(secondRune)}";
        }

        return System.Text.Rune.ToUpperInvariant(firstRune).ToString();
    }

    public static string TruncateText(
        string text,
        SKFont font,
        float maxWidth,
        SkFallbackFontSet? fallbackFonts = null
    )
        => SkTextFallback.TruncateText(text, font, maxWidth, fallbackFonts);

    public static float DrawHeaderWithDonut(
        SKCanvas canvas,
        CardStatsRenderData data,
        string subtitleTag,
        SKTypeface boldTypeface,
        SKTypeface regularTypeface,
        SkFallbackFontSet? fallbackFonts = null
    )
        => DrawHeaderWithDonut(canvas, data, subtitleTag, new SkTypefaceBundle(boldTypeface, regularTypeface, fallbackFonts));

    public static float DrawHeaderWithDonut(
        SKCanvas canvas,
        CardStatsRenderData data,
        string subtitleTag,
        SkTypefaceBundle typefaces
    )
    {
        var boldTypeface = typefaces.Bold;
        var regularTypeface = typefaces.Regular;
        var fallbackFonts = typefaces.FallbackFonts;
        var headerRect = new SKRect(OuterPadding, OuterPadding, CanvasWidth - OuterPadding, OuterPadding + HeaderHeight);
        DrawRoundedPanel(canvas, headerRect, 18f, CardStatsPalette.Surface, CardStatsPalette.Border);

        // Left purple accent stripe
        var stripeRect = new SKRect(headerRect.Left, headerRect.Top + 16f, headerRect.Left + 6f, headerRect.Bottom - 16f);
        using (var stripePaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.AccentPurple })
        {
            canvas.DrawRoundRect(stripeRect, 3f, 3f, stripePaint);
        }

        var leftX = headerRect.Left + 30f;
        var donutCenterX = headerRect.Right - 112f;
        var donutCenterY = headerRect.MidY;
        var textMaxWidth = donutCenterX - 104f - leftX;

        using var titleFont = CreateCrispFont(boldTypeface, 30f);
        using var tagFont = CreateCrispFont(boldTypeface, 13f);
        using var labelFont = CreateCrispFont(regularTypeface, 15.5f);
        using var valueFont = CreateCrispFont(boldTypeface, 21f);

        using var primaryPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextPrimary };
        using var secondaryPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextSecondary };
        using var accentPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.AccentPurpleLight };

        var displayName = string.IsNullOrWhiteSpace(data.Nickname) ? "Traveler" : data.Nickname;
        var truncatedName = TruncateText(displayName, titleFont, textMaxWidth - 170f, fallbackFonts);
        SkTextFallback.DrawText(canvas, truncatedName, new SKPoint(leftX, headerRect.Top + 44f), SKTextAlign.Left, titleFont, primaryPaint, fallbackFonts);

        // Subtitle pill next to nickname
        var nameWidth = SkTextFallback.MeasureText(truncatedName, titleFont, fallbackFonts);
        var pillWidth = tagFont.MeasureText(subtitleTag) + 24f;
        var pillX = Math.Min(leftX + nameWidth + 16f, headerRect.Right - 240f - pillWidth);
        if (pillX > leftX + nameWidth + 8f)
        {
            var pillRect = new SKRect(pillX, headerRect.Top + 21f, pillX + pillWidth, headerRect.Top + 46f);
            DrawRoundedPanel(canvas, pillRect, 12.5f, CardStatsPalette.SurfaceElevated, CardStatsPalette.AccentPurple, 1.2f);
            canvas.DrawText(subtitleTag, pillRect.MidX, pillRect.Top + 17f, SKTextAlign.Center, tagFont, accentPaint);
        }

        // UID & Time Period
        var metaText = TruncateText($"UID: {data.Uid}   |   Period: {data.PeriodDescription}", labelFont, textMaxWidth, fallbackFonts);
        SkTextFallback.DrawText(canvas, metaText, new SKPoint(leftX, headerRect.Top + 74f), SKTextAlign.Left, labelFont, secondaryPaint, fallbackFonts);

        // KPI pills row: Total Games / Wins / Losses
        var losses = Math.Max(0, data.TotalGames - data.TotalWins);
        var kpiY = headerRect.Top + 93f;
        const float kpiHeight = 50f;
        const float kpiWidth = 195f;
        const float kpiGap = 14f;

        DrawKpiMiniCard(canvas, new SKRect(leftX, kpiY, leftX + kpiWidth, kpiY + kpiHeight), "TOTAL GAMES", $"{data.TotalGames}", CardStatsPalette.UsageBlue, labelFont, valueFont);
        DrawKpiMiniCard(canvas, new SKRect(leftX + kpiWidth + kpiGap, kpiY, leftX + kpiWidth * 2 + kpiGap, kpiY + kpiHeight), "WINS", $"{data.TotalWins}", CardStatsPalette.WinGreen, labelFont, valueFont);
        DrawKpiMiniCard(canvas, new SKRect(leftX + (kpiWidth + kpiGap) * 2, kpiY, leftX + kpiWidth * 3 + kpiGap * 2, kpiY + kpiHeight), "LOSSES", $"{losses}", CardStatsPalette.LossCoral, labelFont, valueFont);

        // Overall Win Rate Donut Gauge on right
        DrawWinRateDonut(canvas, donutCenterX, donutCenterY, 54f, data.OverallWinRate, boldTypeface, regularTypeface);

        return headerRect.Bottom;
    }

    internal static void DrawKpiMiniCard(
        SKCanvas canvas,
        SKRect rect,
        string label,
        string value,
        SKColor accentColor,
        SKFont labelFont,
        SKFont valueFont
    )
    {
        DrawRoundedPanel(canvas, rect, 11f, CardStatsPalette.SurfaceElevated, CardStatsPalette.Border, 1f);
        using var smallLabelFont = CreateCrispFont(labelFont.Typeface!, 12f);
        using var mutedPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextMuted };
        using var valPaint = new SKPaint { IsAntialias = true, Color = accentColor };

        canvas.DrawText(label, rect.Left + 14f, rect.Top + 18f, SKTextAlign.Left, smallLabelFont, mutedPaint);
        canvas.DrawText(value, rect.Left + 14f, rect.Top + 41f, SKTextAlign.Left, valueFont, valPaint);
    }

    internal static void DrawWinRateDonut(
        SKCanvas canvas,
        float cx,
        float cy,
        float radius,
        float winRate,
        SKTypeface boldTypeface,
        SKTypeface regularTypeface
    )
    {
        var clampedRate = Math.Clamp(winRate, 0f, 1f);
        var arcRect = new SKRect(cx - radius, cy - radius, cx + radius, cy + radius);
        const float strokeWidth = 13f;

        using var trackPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = strokeWidth,
            Color = CardStatsPalette.LossCoral.WithAlpha(90)
        };
        canvas.DrawCircle(cx, cy, radius, trackPaint);

        if (clampedRate > 0f)
        {
            using var winPaint = new SKPaint
            {
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = strokeWidth,
                StrokeCap = SKStrokeCap.Round,
                Color = clampedRate >= 0.5f ? CardStatsPalette.WinGreen : CardStatsPalette.ActionAmber
            };
            using var pathBuilder = new SKPathBuilder();
            pathBuilder.AddArc(arcRect, -90f, clampedRate * 360f);
            using var arcPath = pathBuilder.Detach();
            canvas.DrawPath(arcPath, winPaint);
        }

        using var pctFont = CreateCrispFont(boldTypeface, 20f);
        using var subFont = CreateCrispFont(regularTypeface, 11.5f);
        using var pctPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextPrimary };
        using var subPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextSecondary };

        canvas.DrawText(FormatWinRate(clampedRate), cx, cy + 5f, SKTextAlign.Center, pctFont, pctPaint);
        canvas.DrawText("WIN RATE", cx, cy + 21f, SKTextAlign.Center, subFont, subPaint);
    }

    public static void DrawFooter(
        SKCanvas canvas,
        CardStatsRenderData data,
        float y,
        SKTypeface regularTypeface
    )
    {
        var footerText = data.IsPercentThreshold
            ? $"Win rate rankings include characters with use count > {data.MinUseCountThreshold} ({data.MinUseCountInput} of {data.TotalGames} total games)."
            : $"Win rate rankings include characters with use count > {data.MinUseCountThreshold}.";

        using var font = CreateCrispFont(regularTypeface, 14.5f);
        using var paint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextMuted };
        canvas.DrawText(footerText, OuterPadding + 4f, y, SKTextAlign.Left, font, paint);
    }

    public static MemoryStream EncodePngToMemoryStream(SKBitmap bitmap)
    {
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidOperationException("Failed to encode card stats image to PNG.");
        var stream = new MemoryStream();
        encoded.SaveTo(stream);
        stream.Position = 0;
        return stream;
    }
}
