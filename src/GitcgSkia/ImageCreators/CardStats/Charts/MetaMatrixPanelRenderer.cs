using System.Globalization;
using GitcgSharp.Shared.ImageCreators.CardStats.Abstractions;
using SkiaSharp;

namespace GitcgSkia.ImageCreators.CardStats.Charts;

internal readonly record struct MetaMatrixInput(
    IReadOnlyList<CardStatRenderItem> Characters,
    float OverallWinRate,
    LoadedCardIcons Icons
);

internal static class MetaMatrixPanelRenderer
{
    private const float IconRadius = 19f;
    private const float MinSeparation = 28f;

    private readonly record struct MetaMatrixMetrics(float XMax, float AvgUse, float MidX, float MidY);

    public static void Draw(
        SKCanvas canvas,
        SKRect panelRect,
        MetaMatrixInput input,
        ChartTypefaces typefaces
    )
    {
        using var context = new ChartPanelContext(typefaces);
        ChartDrawingHelpers.DrawPanelFrameAndTitle(canvas, panelRect, "META MATRIX: USE COUNT VS WIN RATE", context);
        ChartDrawingHelpers.DrawHeaderSubtitle(canvas, panelRect, $"Showing {input.Characters.Count} used character(s)", context);

        var plotRect = new SKRect(
            panelRect.Left + 68f,
            panelRect.Top + 48f,
            panelRect.Right - 28f,
            panelRect.Bottom - 44f
        );

        if (input.Characters.Count == 0)
        {
            DrawEmptyNotice(canvas, plotRect, context);
            return;
        }

        var metrics = ComputeMetrics(plotRect, input.Characters, input.OverallWinRate);

        DrawQuadrants(canvas, plotRect, metrics);
        DrawGridlines(canvas, plotRect, metrics.XMax, context);
        DrawDividers(canvas, plotRect, metrics);
        DrawQuadrantLabels(canvas, plotRect, typefaces.Bold);
        DrawReferenceTags(canvas, plotRect, metrics, input.OverallWinRate, typefaces.Bold);
        DrawCharacterIcons(canvas, plotRect, metrics.XMax, input, typefaces);
    }

    private static void DrawEmptyNotice(SKCanvas canvas, SKRect plotRect, ChartPanelContext context)
    {
        canvas.DrawText(
            "No character usage data recorded in this period.",
            plotRect.MidX,
            plotRect.MidY,
            SKTextAlign.Center,
            context.AxisFont,
            context.SecondaryPaint
        );
    }

    private static MetaMatrixMetrics ComputeMetrics(
        SKRect plotRect,
        IReadOnlyList<CardStatRenderItem> characters,
        float overallWinRate
    )
    {
        var maxUse = Math.Max(1, characters.Max(c => c.UseCount));
        var xMax = Math.Max(2f, maxUse * 1.12f);
        var avgUse = (float)characters.Average(c => c.UseCount);
        var midX = plotRect.Left + (plotRect.Width * Math.Clamp(avgUse / xMax, 0.1f, 0.9f));
        var clampedAvgWr = Math.Clamp(overallWinRate, 0.05f, 0.95f);
        var midY = plotRect.Bottom - (plotRect.Height * clampedAvgWr);
        return new MetaMatrixMetrics(xMax, avgUse, midX, midY);
    }

    private static void DrawQuadrants(SKCanvas canvas, SKRect plotRect, MetaMatrixMetrics metrics)
    {
        DrawQuadrantTint(canvas, new SKRect(metrics.MidX, plotRect.Top, plotRect.Right, metrics.MidY), CardStatsPalette.WinGreen.WithAlpha(18));
        DrawQuadrantTint(canvas, new SKRect(plotRect.Left, plotRect.Top, metrics.MidX, metrics.MidY), CardStatsPalette.UsageBlue.WithAlpha(16));
        DrawQuadrantTint(canvas, new SKRect(metrics.MidX, metrics.MidY, plotRect.Right, plotRect.Bottom), CardStatsPalette.ActionAmber.WithAlpha(14));
        DrawQuadrantTint(canvas, new SKRect(plotRect.Left, metrics.MidY, metrics.MidX, plotRect.Bottom), CardStatsPalette.SurfaceElevated.WithAlpha(45));
    }

    private static void DrawGridlines(SKCanvas canvas, SKRect plotRect, float xMax, ChartPanelContext context)
    {
        for (var step = 0; step <= ChartDrawingHelpers.GridStepCount; step++)
        {
            var ratio = step * 0.25f;
            var y = plotRect.Bottom - (plotRect.Height * ratio);
            ChartDrawingHelpers.DrawHorizontalGridLine(canvas, plotRect, y, $"{step * 25}%", context);
        }

        for (var step = 0; step <= ChartDrawingHelpers.GridStepCount; step++)
        {
            var useVal = (int)Math.Round(xMax * step / 4f);
            var x = plotRect.Left + (plotRect.Width * (step / 4f));
            canvas.DrawLine(x, plotRect.Top, x, plotRect.Bottom, context.GridPaint);
            canvas.DrawText($"{useVal}", x, plotRect.Bottom + 18f, SKTextAlign.Center, context.AxisFont, context.MutedPaint);
        }

        canvas.DrawText("Use Count (Games)", plotRect.MidX, plotRect.Bottom + 36f, SKTextAlign.Center, context.AxisFont, context.SecondaryPaint);
    }

    private static void DrawDividers(SKCanvas canvas, SKRect plotRect, MetaMatrixMetrics metrics)
    {
        using var dividerPaint = ChartDrawingHelpers.CreateDashedStrokePaint(5f, 190);
        canvas.DrawLine(metrics.MidX, plotRect.Top, metrics.MidX, plotRect.Bottom, dividerPaint);
        canvas.DrawLine(plotRect.Left, metrics.MidY, plotRect.Right, metrics.MidY, dividerPaint);
    }

    private static void DrawQuadrantLabels(SKCanvas canvas, SKRect plotRect, SKTypeface boldTypeface)
    {
        using var quadFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 14f);
        using var qGreen = new SKPaint { IsAntialias = true, Color = CardStatsPalette.WinGreen.WithAlpha(190) };
        using var qBlue = new SKPaint { IsAntialias = true, Color = CardStatsPalette.UsageBlue.WithAlpha(190) };
        using var qAmber = new SKPaint { IsAntialias = true, Color = CardStatsPalette.ActionAmber.WithAlpha(190) };
        using var qMuted = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextMuted.WithAlpha(190) };

        canvas.DrawText("CORE CARRIES", plotRect.Right - 10f, plotRect.Top + 18f, SKTextAlign.Right, quadFont, qGreen);
        canvas.DrawText("HIDDEN GEMS", plotRect.Left + 10f, plotRect.Top + 18f, SKTextAlign.Left, quadFont, qBlue);
        canvas.DrawText("COMFORT PICKS", plotRect.Right - 10f, plotRect.Bottom - 10f, SKTextAlign.Right, quadFont, qAmber);
        canvas.DrawText("NICHE / TESTING", plotRect.Left + 10f, plotRect.Bottom - 10f, SKTextAlign.Left, quadFont, qMuted);
    }

    private static void DrawReferenceTags(
        SKCanvas canvas,
        SKRect plotRect,
        MetaMatrixMetrics metrics,
        float overallWinRate,
        SKTypeface boldTypeface
    )
    {
        using var refLabelFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 12f);

        var avgUseLabel = string.Create(CultureInfo.InvariantCulture, $"Avg {metrics.AvgUse:F1}g");
        var avgUseAlignLeft = metrics.MidX <= plotRect.MidX;
        var avgAnchorX = avgUseAlignLeft ? metrics.MidX + 6f : metrics.MidX - 6f;
        DrawReferenceTag(canvas, avgUseLabel, avgAnchorX, plotRect.Top + 34f, avgUseAlignLeft, refLabelFont);

        var overallWrLabel = $"Overall {CardStatsSkiaHelpers.FormatWinRate(overallWinRate)}";
        var wrLabelY = metrics.MidY >= plotRect.Top + 56f ? metrics.MidY - 12f : metrics.MidY + 14f;
        DrawReferenceTag(canvas, overallWrLabel, plotRect.Right - 8f, wrLabelY, alignLeft: false, refLabelFont);
    }

    private static void DrawCharacterIcons(
        SKCanvas canvas,
        SKRect plotRect,
        float xMax,
        MetaMatrixInput input,
        ChartTypefaces typefaces
    )
    {
        var placedCenters = new List<SKPoint>(input.Characters.Count);

        foreach (var item in input.Characters)
        {
            var trueX = plotRect.Left + (plotRect.Width * Math.Clamp(item.UseCount / xMax, 0.03f, 0.97f));
            var trueY = plotRect.Bottom - (plotRect.Height * Math.Clamp(item.WinRate, 0.03f, 0.97f));
            var drawPoint = ScatterCollisionResolver.ResolveCollision(
                new SKPoint(trueX, trueY),
                plotRect,
                IconRadius + 2f,
                MinSeparation,
                placedCenters
            );
            placedCenters.Add(drawPoint);

            var iconRect = new SKRect(
                drawPoint.X - IconRadius,
                drawPoint.Y - IconRadius,
                drawPoint.X + IconRadius,
                drawPoint.Y + IconRadius
            );

            CardStatsSkiaHelpers.DrawCardIconOrPlaceholder(
                canvas,
                input.Icons.GetIcon(item.IconUrl),
                item.Name,
                iconRect,
                cornerRadius: IconRadius,
                circular: true,
                new SkTypefaceBundle(typefaces.Bold, typefaces.Regular, typefaces.FallbackFonts)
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

        var left = alignLeft ? anchorX : anchorX - width - (padX * 2f);
        var rect = new SKRect(
            left,
            baselineY + metrics.Ascent - padY,
            left + width + (padX * 2f),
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
        {
            return;
        }

        using var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = color
        };
        canvas.DrawRect(rect, paint);
    }
}
