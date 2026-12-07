using System.Globalization;
using GitcgSharp.Shared.ImageCreators.CardStats.Abstractions;
using SkiaSharp;

namespace GitcgSkia.ImageCreators.CardStats.Charts;

public class ChartsCardStatsImageCreator(
    ImageCacheService imageCacheService
) : ICardStatsImageCreator
{
    private const int CanvasHeight = 980;
    private const float ScatterPanelHeight = 420f;
    private const float TrendPanelHeight = 290f;
    private const int MaxScatterCharacters = 30;

    public async Task<Stream> CreateImageAsync(
        CardStatsRenderData data,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(data);

        var scatterChars = data.UsedCharacters
            .Take(MaxScatterCharacters)
            .ToArray();

        using var icons = await CardStatsSkiaHelpers.LoadDistinctIconsAsync(
            imageCacheService,
            scatterChars,
            cancellationToken
        );

        using var boldTypeface = await SkAssetsUtils.LoadRobotoBoldFontAsync();
        using var regularTypeface = await SkAssetsUtils.LoadRobotoRegularFontAsync();

        using var bitmap = new SKBitmap(CardStatsSkiaHelpers.CanvasWidth, CanvasHeight);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(CardStatsPalette.Background);

        var headerBottom = CardStatsSkiaHelpers.DrawHeaderWithDonut(
            canvas,
            data,
            "ANALYTICS",
            boldTypeface,
            regularTypeface
        );

        const float panelLeft = CardStatsSkiaHelpers.OuterPadding;
        const float panelWidth = CardStatsSkiaHelpers.CanvasWidth - CardStatsSkiaHelpers.OuterPadding * 2;

        var scatterTop = headerBottom + CardStatsSkiaHelpers.PanelGap;
        var scatterRect = new SKRect(panelLeft, scatterTop, panelLeft + panelWidth, scatterTop + ScatterPanelHeight);
        DrawMetaMatrixPanel(
            canvas,
            scatterRect,
            scatterChars,
            data.OverallWinRate,
            icons,
            boldTypeface,
            regularTypeface
        );

        var trendTop = scatterRect.Bottom + CardStatsSkiaHelpers.PanelGap;
        var trendRect = new SKRect(panelLeft, trendTop, panelLeft + panelWidth, trendTop + TrendPanelHeight);
        DrawTrendPanel(
            canvas,
            trendRect,
            data.SnapshotTrend,
            data.IsIntervalTrend,
            data.OverallWinRate,
            boldTypeface,
            regularTypeface
        );

        CardStatsSkiaHelpers.DrawFooter(
            canvas,
            data,
            trendRect.Bottom + 24f,
            regularTypeface
        );

        return CardStatsSkiaHelpers.EncodePngToMemoryStream(bitmap);
    }

    private static void DrawMetaMatrixPanel(
        SKCanvas canvas,
        SKRect panelRect,
        IReadOnlyList<CardStatRenderItem> characters,
        float overallWinRate,
        LoadedCardIcons icons,
        SKTypeface boldTypeface,
        SKTypeface regularTypeface
    )
    {
        CardStatsSkiaHelpers.DrawRoundedPanel(canvas, panelRect, 14f, CardStatsPalette.Surface, CardStatsPalette.Border);

        using var titleFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 18f);
        using var axisFont = CardStatsSkiaHelpers.CreateCrispFont(regularTypeface, 13.5f);
        using var quadFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 14f);

        using var titlePaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextPrimary };
        using var mutedPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextMuted };
        using var secondaryPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextSecondary };

        canvas.DrawText("META MATRIX: USE COUNT VS WIN RATE", panelRect.Left + 20f, panelRect.Top + 28f, SKTextAlign.Left, titleFont, titlePaint);
        canvas.DrawText($"Showing {characters.Count} used character(s)", panelRect.Right - 20f, panelRect.Top + 28f, SKTextAlign.Right, axisFont, secondaryPaint);

        var plotRect = new SKRect(
            panelRect.Left + 68f,
            panelRect.Top + 48f,
            panelRect.Right - 28f,
            panelRect.Bottom - 44f
        );

        if (characters.Count == 0)
        {
            canvas.DrawText(
                "No character usage data recorded in this period.",
                plotRect.MidX,
                plotRect.MidY,
                SKTextAlign.Center,
                axisFont,
                secondaryPaint
            );
            return;
        }

        var maxUse = Math.Max(1, characters.Max(c => c.UseCount));
        var xMax = Math.Max(2f, maxUse * 1.12f);
        var avgUse = (float)characters.Average(c => c.UseCount);
        var midX = plotRect.Left + plotRect.Width * Math.Clamp(avgUse / xMax, 0.1f, 0.9f);
        var clampedAvgWr = Math.Clamp(overallWinRate, 0.05f, 0.95f);
        var midY = plotRect.Bottom - plotRect.Height * clampedAvgWr;

        // Subtle quadrant tints
        DrawQuadrantTint(canvas, new SKRect(midX, plotRect.Top, plotRect.Right, midY), CardStatsPalette.WinGreen.WithAlpha(18));
        DrawQuadrantTint(canvas, new SKRect(plotRect.Left, plotRect.Top, midX, midY), CardStatsPalette.UsageBlue.WithAlpha(16));
        DrawQuadrantTint(canvas, new SKRect(midX, midY, plotRect.Right, plotRect.Bottom), CardStatsPalette.ActionAmber.WithAlpha(14));
        DrawQuadrantTint(canvas, new SKRect(plotRect.Left, midY, midX, plotRect.Bottom), CardStatsPalette.SurfaceElevated.WithAlpha(45));

        // Horizontal Y-axis gridlines (0%, 25%, 50%, 75%, 100%)
        using var gridPaint = new SKPaint { IsAntialias = true, StrokeWidth = 1f, Color = CardStatsPalette.GridLine };
        for (var step = 0; step <= 4; step++)
        {
            var ratio = step * 0.25f;
            var y = plotRect.Bottom - plotRect.Height * ratio;
            canvas.DrawLine(plotRect.Left, y, plotRect.Right, y, gridPaint);
            canvas.DrawText($"{step * 25}%", plotRect.Left - 10f, y + 4f, SKTextAlign.Right, axisFont, mutedPaint);
        }

        // X-axis tick labels
        for (var step = 0; step <= 4; step++)
        {
            var useVal = (int)Math.Round(xMax * step / 4f);
            var x = plotRect.Left + plotRect.Width * (step / 4f);
            canvas.DrawLine(x, plotRect.Top, x, plotRect.Bottom, gridPaint);
            canvas.DrawText($"{useVal}", x, plotRect.Bottom + 18f, SKTextAlign.Center, axisFont, mutedPaint);
        }

        canvas.DrawText("Use Count (Games)", plotRect.MidX, plotRect.Bottom + 36f, SKTextAlign.Center, axisFont, secondaryPaint);

        // Quadrant dividers (Avg Use & Overall Win Rate)
        using var dashEffect = SKPathEffect.CreateDash([5f, 5f], 0f);
        using var dividerPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.5f,
            Color = CardStatsPalette.ReferenceGold.WithAlpha(190),
            PathEffect = dashEffect
        };
        canvas.DrawLine(midX, plotRect.Top, midX, plotRect.Bottom, dividerPaint);
        canvas.DrawLine(plotRect.Left, midY, plotRect.Right, midY, dividerPaint);

        // Quadrant labels
        using var qGreen = new SKPaint { IsAntialias = true, Color = CardStatsPalette.WinGreen.WithAlpha(190) };
        using var qBlue = new SKPaint { IsAntialias = true, Color = CardStatsPalette.UsageBlue.WithAlpha(190) };
        using var qAmber = new SKPaint { IsAntialias = true, Color = CardStatsPalette.ActionAmber.WithAlpha(190) };
        using var qMuted = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextMuted.WithAlpha(190) };

        canvas.DrawText("CORE CARRIES", plotRect.Right - 10f, plotRect.Top + 18f, SKTextAlign.Right, quadFont, qGreen);
        canvas.DrawText("HIDDEN GEMS", plotRect.Left + 10f, plotRect.Top + 18f, SKTextAlign.Left, quadFont, qBlue);
        canvas.DrawText("COMFORT PICKS", plotRect.Right - 10f, plotRect.Bottom - 10f, SKTextAlign.Right, quadFont, qAmber);
        canvas.DrawText("NICHE / TESTING", plotRect.Left + 10f, plotRect.Bottom - 10f, SKTextAlign.Left, quadFont, qMuted);

        // Reference line labels so both dashed crosshairs are self-explanatory
        using var refLabelFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 12f);
        var avgUseLabel = string.Create(CultureInfo.InvariantCulture, $"Avg {avgUse:F1}g");
        var avgUseAlignLeft = midX <= plotRect.MidX;
        DrawReferenceTag(
            canvas,
            avgUseLabel,
            avgUseAlignLeft ? midX + 6f : midX - 6f,
            plotRect.Top + 34f,
            alignLeft: avgUseAlignLeft,
            refLabelFont
        );

        var overallWrLabel = $"Overall {CardStatsSkiaHelpers.FormatWinRate(overallWinRate)}";
        var wrLabelY = midY >= plotRect.Top + 56f ? midY - 12f : midY + 14f;
        DrawReferenceTag(
            canvas,
            overallWrLabel,
            plotRect.Right - 8f,
            wrLabelY,
            alignLeft: false,
            refLabelFont
        );

        // Plot character avatars with tight local clustering and no tether line segments
        const float iconRadius = 19f;
        const float minSeparation = 28f;
        var placedCenters = new List<SKPoint>(characters.Count);

        foreach (var item in characters)
        {
            var trueX = plotRect.Left + plotRect.Width * Math.Clamp(item.UseCount / xMax, 0.03f, 0.97f);
            var trueY = plotRect.Bottom - plotRect.Height * Math.Clamp(item.WinRate, 0.03f, 0.97f);
            var truePoint = new SKPoint(trueX, trueY);

            var drawPoint = ResolveCollision(truePoint, plotRect, iconRadius + 2f, minSeparation, placedCenters);
            placedCenters.Add(drawPoint);

            var iconRect = new SKRect(
                drawPoint.X - iconRadius,
                drawPoint.Y - iconRadius,
                drawPoint.X + iconRadius,
                drawPoint.Y + iconRadius
            );

            CardStatsSkiaHelpers.DrawCardIconOrPlaceholder(
                canvas,
                icons.GetIcon(item.IconUrl),
                item.Name,
                iconRect,
                cornerRadius: iconRadius,
                circular: true,
                boldTypeface
            );
        }
    }

    private static void DrawReferenceTag(
        SKCanvas canvas,
        string text,
        float anchorX,
        float baselineY,
        bool alignLeft,
        SKFont font
    )
    {
        var width = font.MeasureText(text);
        var metrics = font.Metrics;
        const float padX = 6f;
        const float padY = 3f;

        var left = alignLeft ? anchorX : anchorX - width - padX * 2f;
        var rect = new SKRect(
            left,
            baselineY + metrics.Ascent - padY,
            left + width + padX * 2f,
            baselineY + metrics.Descent + padY
        );

        using var bgPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = CardStatsPalette.Background.WithAlpha(205)
        };
        canvas.DrawRoundRect(rect, 4f, 4f, bgPaint);

        using var textPaint = new SKPaint
        {
            IsAntialias = true,
            Color = CardStatsPalette.ReferenceGold
        };
        canvas.DrawText(text, rect.Left + padX, baselineY, SKTextAlign.Left, font, textPaint);
    }

    private static void DrawQuadrantTint(SKCanvas canvas, SKRect rect, SKColor color)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
            return;

        using var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = color
        };
        canvas.DrawRect(rect, paint);
    }

    internal static SKPoint ResolveCollision(
        SKPoint origin,
        SKRect bounds,
        float margin,
        float minSeparation,
        List<SKPoint> placed
    )
    {
        var minX = bounds.Left + margin;
        var maxX = bounds.Right - margin;
        var minY = bounds.Top + margin;
        var maxY = bounds.Bottom - margin;

        SKPoint ClampToBounds(SKPoint p) => new(
            Math.Clamp(p.X, minX, maxX),
            Math.Clamp(p.Y, minY, maxY)
        );

        var clampedOrigin = ClampToBounds(origin);
        if (!Collides(clampedOrigin, minSeparation, placed))
            return clampedOrigin;

        var ringRadii = new[] { minSeparation, minSeparation * 1.8f, minSeparation * 2.6f };
        for (var ringIndex = 0; ringIndex < ringRadii.Length; ringIndex++)
        {
            var radius = ringRadii[ringIndex];
            var steps = 8 * (ringIndex + 1);
            for (var step = 0; step < steps; step++)
            {
                var angle = step * (2f * MathF.PI / steps);
                var candidate = ClampToBounds(new SKPoint(
                    origin.X + radius * MathF.Cos(angle),
                    origin.Y + radius * MathF.Sin(angle)
                ));

                if (!Collides(candidate, minSeparation, placed))
                    return candidate;
            }
        }

        return clampedOrigin;
    }

    private static bool Collides(SKPoint candidate, float minSeparation, List<SKPoint> placed)
    {
        var sqSep = minSeparation * minSeparation;
        foreach (var existing in placed)
        {
            var dx = candidate.X - existing.X;
            var dy = candidate.Y - existing.Y;
            if (dx * dx + dy * dy < sqSep)
                return true;
        }
        return false;
    }

    internal static (float MinRate, float MaxRate) ComputeTrendYAxisRange(
        IReadOnlyList<SnapshotTrendPoint> trendPoints,
        float overallWinRate
    )
    {
        var minWr = Math.Clamp(overallWinRate, 0f, 1f);
        var maxWr = minWr;

        foreach (var pt in trendPoints)
        {
            var wr = Math.Clamp(pt.WinRate, 0f, 1f);
            if (wr < minWr) minWr = wr;
            if (wr > maxWr) maxWr = wr;
        }

        const float pad = 0.05f;
        const float minSpan = 0.10f;

        var low = Math.Max(0f, minWr - pad);
        var high = Math.Min(1f, maxWr + pad);

        var span = high - low;
        if (span < minSpan)
        {
            var center = (low + high) / 2f;
            low = Math.Max(0f, center - minSpan / 2f);
            high = Math.Min(1f, low + minSpan);
            if (high - low < minSpan)
            {
                low = Math.Max(0f, high - minSpan);
            }
        }

        return (low, high);
    }

    private static void DrawTrendPanel(
        SKCanvas canvas,
        SKRect panelRect,
        IReadOnlyList<SnapshotTrendPoint> trendPoints,
        bool isIntervalTrend,
        float overallWinRate,
        SKTypeface boldTypeface,
        SKTypeface regularTypeface
    )
    {
        CardStatsSkiaHelpers.DrawRoundedPanel(canvas, panelRect, 14f, CardStatsPalette.Surface, CardStatsPalette.Border);

        using var titleFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 18f);
        using var axisFont = CardStatsSkiaHelpers.CreateCrispFont(regularTypeface, 13.5f);
        using var pointFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 13f);
        using var noticeTitleFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 16f);

        using var titlePaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextPrimary };
        using var mutedPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextMuted };
        using var secondaryPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextSecondary };

        canvas.DrawText("WIN RATE TREND OVER TIME", panelRect.Left + 20f, panelRect.Top + 28f, SKTextAlign.Left, titleFont, titlePaint);

        var plotRect = new SKRect(
            panelRect.Left + 68f,
            panelRect.Top + 48f,
            panelRect.Right - 36f,
            panelRect.Bottom - 40f
        );

        if (trendPoints.Count < 2)
        {
            canvas.DrawText(
                "Not enough snapshot history in this period to plot a trend line (requires at least 2 snapshots).",
                plotRect.MidX,
                plotRect.MidY - 8f,
                SKTextAlign.Center,
                noticeTitleFont,
                secondaryPaint
            );
            canvas.DrawText(
                "Tip: Enable daily snapshots (/card-snapshot daily) or save custom milestones (/card-snapshot save).",
                plotRect.MidX,
                plotRect.MidY + 16f,
                SKTextAlign.Center,
                axisFont,
                mutedPaint
            );
            return;
        }

        var modeLabel = isIntervalTrend
            ? $"{trendPoints.Count} intervals (per-step win rate)"
            : $"{trendPoints.Count} snapshot points (cumulative)";
        canvas.DrawText(
            modeLabel,
            panelRect.Right - 20f,
            panelRect.Top + 28f,
            SKTextAlign.Right,
            axisFont,
            secondaryPaint
        );

        var (minRate, maxRate) = ComputeTrendYAxisRange(trendPoints, overallWinRate);
        var span = Math.Max(0.01f, maxRate - minRate);

        float MapY(float rate)
        {
            var normalized = Math.Clamp((rate - minRate) / span, 0f, 1f);
            return plotRect.Bottom - plotRect.Height * normalized;
        }

        // Auto-scaled Y-axis gridlines
        using var gridPaint = new SKPaint { IsAntialias = true, StrokeWidth = 1f, Color = CardStatsPalette.GridLine };
        for (var step = 0; step <= 4; step++)
        {
            var ratio = step * 0.25f;
            var tickRate = minRate + span * ratio;
            var y = plotRect.Bottom - plotRect.Height * ratio;
            canvas.DrawLine(plotRect.Left, y, plotRect.Right, y, gridPaint);
            canvas.DrawText(
                CardStatsSkiaHelpers.FormatShortWinRate(tickRate),
                plotRect.Left - 10f,
                y + 4f,
                SKTextAlign.Right,
                axisFont,
                mutedPaint
            );
        }

        // Overall win-rate reference line
        var refY = MapY(overallWinRate);
        using var dashEffect = SKPathEffect.CreateDash([4f, 4f], 0f);
        using var refPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.5f,
            Color = CardStatsPalette.ReferenceGold.WithAlpha(180),
            PathEffect = dashEffect
        };
        canvas.DrawLine(plotRect.Left, refY, plotRect.Right, refY, refPaint);

        // Compute screen points
        var screenPoints = new SKPoint[trendPoints.Count];
        for (var i = 0; i < trendPoints.Count; i++)
        {
            var x = plotRect.Left + plotRect.Width * ((float)i / (trendPoints.Count - 1));
            var y = MapY(trendPoints[i].WinRate);
            screenPoints[i] = new SKPoint(x, y);
        }

        // Build area path
        using var areaBuilder = new SKPathBuilder();
        areaBuilder.MoveTo(screenPoints[0].X, plotRect.Bottom);
        foreach (var pt in screenPoints)
        {
            areaBuilder.LineTo(pt.X, pt.Y);
        }
        areaBuilder.LineTo(screenPoints[^1].X, plotRect.Bottom);
        areaBuilder.Close();
        using var areaPath = areaBuilder.Detach();

        using var areaShader = SKShader.CreateLinearGradient(
            new SKPoint(0, plotRect.Top),
            new SKPoint(0, plotRect.Bottom),
            [CardStatsPalette.AccentPurple.WithAlpha(115), CardStatsPalette.AccentPurple.WithAlpha(10)],
            SKShaderTileMode.Clamp
        );
        using var areaPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Shader = areaShader
        };
        canvas.DrawPath(areaPath, areaPaint);

        // Build line path
        using var lineBuilder = new SKPathBuilder();
        lineBuilder.MoveTo(screenPoints[0]);
        for (var i = 1; i < screenPoints.Length; i++)
        {
            lineBuilder.LineTo(screenPoints[i]);
        }
        using var linePath = lineBuilder.Detach();

        using var linePaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 2.8f,
            StrokeJoin = SKStrokeJoin.Round,
            StrokeCap = SKStrokeCap.Round,
            Color = CardStatsPalette.AccentPurpleLight
        };
        canvas.DrawPath(linePath, linePaint);

        // Draw markers & labels (avoid crowding X-axis labels when many points)
        var labelStep = Math.Max(1, (int)Math.Ceiling(trendPoints.Count / 10.0));
        using var markerFill = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill, Color = CardStatsPalette.AccentPurpleLight };
        using var markerRing = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2f, Color = CardStatsPalette.Background };
        using var valuePaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextPrimary };

        for (var i = 0; i < screenPoints.Length; i++)
        {
            var pt = screenPoints[i];
            var pointData = trendPoints[i];

            canvas.DrawCircle(pt, 5f, markerFill);
            canvas.DrawCircle(pt, 5f, markerRing);

            var isFirstOrLast = i == 0 || i == screenPoints.Length - 1;
            if (isFirstOrLast || i % labelStep == 0)
            {
                var xLabel = CardStatsSkiaHelpers.TruncateText(pointData.Label, axisFont, 88f);
                canvas.DrawText(xLabel, pt.X, plotRect.Bottom + 18f, SKTextAlign.Center, axisFont, mutedPaint);

                var yOffset = pt.Y - plotRect.Top < 26f ? 18f : -10f;
                var gamesText = isIntervalTrend ? $"+{pointData.TotalGames}g" : $"{pointData.TotalGames}g";
                var valueText = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{CardStatsSkiaHelpers.FormatShortWinRate(pointData.WinRate)} ({gamesText})"
                );
                canvas.DrawText(valueText, pt.X, pt.Y + yOffset, SKTextAlign.Center, pointFont, valuePaint);
            }
        }
    }
}
