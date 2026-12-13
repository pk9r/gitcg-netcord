using System.Globalization;
using GitcgSharp.Shared.ImageCreators.CardStats.Abstractions;
using SkiaSharp;

namespace GitcgSkia.ImageCreators.CardStats.Charts;

internal readonly record struct TrendPlotData(
    IReadOnlyList<SnapshotTrendPoint> Points,
    bool IsIntervalTrend,
    float OverallWinRate
);

internal static class TrendPanelRenderer
{
    private readonly record struct TrendAxisScale(float MinRate, float Span)
    {
        public float MapY(SKRect plotRect, float rate)
        {
            var normalized = Math.Clamp((rate - MinRate) / Span, 0f, 1f);
            return plotRect.Bottom - (plotRect.Height * normalized);
        }
    }

    public static void Draw(
        SKCanvas canvas,
        SKRect panelRect,
        TrendPlotData data,
        ChartTypefaces typefaces
    )
    {
        using var context = new ChartPanelContext(typefaces);
        ChartDrawingHelpers.DrawPanelFrameAndTitle(canvas, panelRect, "WIN RATE TREND OVER TIME", context);

        var plotRect = new SKRect(
            panelRect.Left + 68f,
            panelRect.Top + 48f,
            panelRect.Right - 36f,
            panelRect.Bottom - 40f
        );

        if (data.Points.Count < 2)
        {
            DrawInsufficientHistoryNotice(canvas, plotRect, context);
            return;
        }

        var modeLabel = data.IsIntervalTrend
            ? $"{data.Points.Count} intervals (per-step win rate)"
            : $"{data.Points.Count} snapshot points (cumulative)";
        ChartDrawingHelpers.DrawHeaderSubtitle(canvas, panelRect, modeLabel, context);

        var (minRate, maxRate) = ComputeTrendYAxisRange(data.Points, data.OverallWinRate);
        var scale = new TrendAxisScale(minRate, Math.Max(0.01f, maxRate - minRate));

        DrawYAxisGridlines(canvas, plotRect, scale, context);
        DrawOverallReferenceLine(canvas, plotRect, scale.MapY(plotRect, data.OverallWinRate));

        var screenPoints = BuildScreenPoints(plotRect, data.Points, scale);
        DrawAreaGradient(canvas, plotRect, screenPoints);
        DrawTrendLine(canvas, screenPoints);
        DrawMarkersAndLabels(canvas, plotRect, screenPoints, data, context);
    }

    public static (float MinRate, float MaxRate) ComputeTrendYAxisRange(
        IReadOnlyList<SnapshotTrendPoint> trendPoints,
        float overallWinRate
    )
    {
        var minWr = Math.Clamp(overallWinRate, 0f, 1f);
        var maxWr = minWr;

        foreach (var pt in trendPoints)
        {
            var wr = Math.Clamp(pt.WinRate, 0f, 1f);
            minWr = Math.Min(minWr, wr);
            maxWr = Math.Max(maxWr, wr);
        }

        const float pad = 0.05f;
        const float minSpan = 0.10f;

        var low = Math.Max(0f, minWr - pad);
        var high = Math.Min(1f, maxWr + pad);

        if (high - low < minSpan)
        {
            var center = (low + high) / 2f;
            low = Math.Max(0f, center - (minSpan / 2f));
            high = Math.Min(1f, low + minSpan);
            if (high - low < minSpan)
            {
                low = Math.Max(0f, high - minSpan);
            }
        }

        return (low, high);
    }

    private static void DrawInsufficientHistoryNotice(
        SKCanvas canvas,
        SKRect plotRect,
        ChartPanelContext context
    )
    {
        using var noticeTitleFont = CardStatsSkiaHelpers.CreateCrispFont(context.Typefaces.Bold, 16f);
        canvas.DrawText(
            "Not enough snapshot history in this period to plot a trend line (requires at least 2 snapshots).",
            plotRect.MidX,
            plotRect.MidY - 8f,
            SKTextAlign.Center,
            noticeTitleFont,
            context.SecondaryPaint
        );
        canvas.DrawText(
            "Tip: Enable daily snapshots (/card-snapshot daily) or save custom milestones (/card-snapshot save).",
            plotRect.MidX,
            plotRect.MidY + 16f,
            SKTextAlign.Center,
            context.AxisFont,
            context.MutedPaint
        );
    }

    private static void DrawYAxisGridlines(
        SKCanvas canvas,
        SKRect plotRect,
        TrendAxisScale scale,
        ChartPanelContext context
    )
    {
        for (var step = 0; step <= ChartDrawingHelpers.GridStepCount; step++)
        {
            var ratio = step * 0.25f;
            var tickRate = scale.MinRate + (scale.Span * ratio);
            var y = plotRect.Bottom - (plotRect.Height * ratio);
            ChartDrawingHelpers.DrawHorizontalGridLine(
                canvas,
                plotRect,
                y,
                CardStatsSkiaHelpers.FormatShortWinRate(tickRate),
                context
            );
        }
    }

    private static void DrawOverallReferenceLine(SKCanvas canvas, SKRect plotRect, float refY)
    {
        using var refPaint = ChartDrawingHelpers.CreateDashedStrokePaint(4f, 180);
        canvas.DrawLine(plotRect.Left, refY, plotRect.Right, refY, refPaint);
    }

    private static SKPoint[] BuildScreenPoints(
        SKRect plotRect,
        IReadOnlyList<SnapshotTrendPoint> trendPoints,
        TrendAxisScale scale
    )
    {
        var screenPoints = new SKPoint[trendPoints.Count];
        for (var i = 0; i < trendPoints.Count; i++)
        {
            var x = plotRect.Left + (plotRect.Width * ((float)i / (trendPoints.Count - 1)));
            var y = scale.MapY(plotRect, trendPoints[i].WinRate);
            screenPoints[i] = new SKPoint(x, y);
        }
        return screenPoints;
    }

    private static void DrawAreaGradient(SKCanvas canvas, SKRect plotRect, SKPoint[] screenPoints)
    {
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
    }

    private static void DrawTrendLine(SKCanvas canvas, SKPoint[] screenPoints)
    {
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
    }

    private readonly record struct PointLabelStyle(
        bool IsIntervalTrend,
        SKFont PointFont,
        SKPaint ValuePaint,
        ChartPanelContext Context
    );

    private static void DrawMarkersAndLabels(
        SKCanvas canvas,
        SKRect plotRect,
        SKPoint[] screenPoints,
        TrendPlotData data,
        ChartPanelContext context
    )
    {
        var labelStep = Math.Max(1, (int)Math.Ceiling(data.Points.Count / 10.0));
        using var pointFont = CardStatsSkiaHelpers.CreateCrispFont(context.Typefaces.Bold, 13f);
        using var markerFill = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill, Color = CardStatsPalette.AccentPurpleLight };
        using var markerRing = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2f, Color = CardStatsPalette.Background };
        using var valuePaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextPrimary };
        var labelStyle = new PointLabelStyle(data.IsIntervalTrend, pointFont, valuePaint, context);

        for (var i = 0; i < screenPoints.Length; i++)
        {
            var pt = screenPoints[i];
            canvas.DrawCircle(pt, 5f, markerFill);
            canvas.DrawCircle(pt, 5f, markerRing);

            var isFirstOrLast = i == 0 || i == screenPoints.Length - 1;
            if (!isFirstOrLast && i % labelStep != 0)
            {
                continue;
            }

            DrawPointLabels(canvas, plotRect, pt, data.Points[i], labelStyle);
        }
    }

    private static void DrawPointLabels(
        SKCanvas canvas,
        SKRect plotRect,
        SKPoint pt,
        SnapshotTrendPoint pointData,
        PointLabelStyle style
    )
    {
        var xLabel = CardStatsSkiaHelpers.TruncateText(
            pointData.Label,
            style.Context.AxisFont,
            88f,
            style.Context.Typefaces.FallbackFonts
        );
        SkTextFallback.DrawText(
            canvas,
            xLabel,
            new SKPoint(pt.X, plotRect.Bottom + 18f),
            SKTextAlign.Center,
            style.Context.AxisFont,
            style.Context.MutedPaint,
            style.Context.Typefaces.FallbackFonts
        );

        var yOffset = pt.Y - plotRect.Top < 26f ? 18f : -10f;
        var gamesText = style.IsIntervalTrend ? $"+{pointData.TotalGames}g" : $"{pointData.TotalGames}g";
        var valueText = string.Create(
            CultureInfo.InvariantCulture,
            $"{CardStatsSkiaHelpers.FormatShortWinRate(pointData.WinRate)} ({gamesText})"
        );
        canvas.DrawText(valueText, pt.X, pt.Y + yOffset, SKTextAlign.Center, style.PointFont, style.ValuePaint);
    }
}
