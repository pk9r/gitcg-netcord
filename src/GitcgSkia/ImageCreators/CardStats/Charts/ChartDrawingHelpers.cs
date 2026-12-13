using SkiaSharp;

namespace GitcgSkia.ImageCreators.CardStats.Charts;

internal readonly record struct ChartTypefaces(
    SKTypeface Bold,
    SKTypeface Regular,
    SkFallbackFontSet? FallbackFonts = null
);

internal sealed class ChartPanelContext : IDisposable
{
    public ChartPanelContext(ChartTypefaces typefaces)
    {
        Typefaces = typefaces;
        TitleFont = CardStatsSkiaHelpers.CreateCrispFont(typefaces.Bold, 18f);
        AxisFont = CardStatsSkiaHelpers.CreateCrispFont(typefaces.Regular, 13.5f);
        TitlePaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextPrimary };
        MutedPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextMuted };
        SecondaryPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextSecondary };
        GridPaint = new SKPaint { IsAntialias = true, StrokeWidth = 1f, Color = CardStatsPalette.GridLine };
    }

    public ChartTypefaces Typefaces { get; }
    public SKFont TitleFont { get; }
    public SKFont AxisFont { get; }
    public SKPaint TitlePaint { get; }
    public SKPaint MutedPaint { get; }
    public SKPaint SecondaryPaint { get; }
    public SKPaint GridPaint { get; }

    public void Dispose()
    {
        TitleFont.Dispose();
        AxisFont.Dispose();
        TitlePaint.Dispose();
        MutedPaint.Dispose();
        SecondaryPaint.Dispose();
        GridPaint.Dispose();
    }
}

internal static class ChartDrawingHelpers
{
    public const int GridStepCount = 4;
    private const float PanelCornerRadius = 14f;

    public static void DrawPanelFrameAndTitle(
        SKCanvas canvas,
        SKRect panelRect,
        string title,
        ChartPanelContext context
    )
    {
        CardStatsSkiaHelpers.DrawRoundedPanel(
            canvas,
            panelRect,
            PanelCornerRadius,
            CardStatsPalette.Surface,
            CardStatsPalette.Border
        );
        canvas.DrawText(
            title,
            panelRect.Left + 20f,
            panelRect.Top + 28f,
            SKTextAlign.Left,
            context.TitleFont,
            context.TitlePaint
        );
    }

    public static void DrawHeaderSubtitle(
        SKCanvas canvas,
        SKRect panelRect,
        string text,
        ChartPanelContext context
    )
    {
        canvas.DrawText(
            text,
            panelRect.Right - 20f,
            panelRect.Top + 28f,
            SKTextAlign.Right,
            context.AxisFont,
            context.SecondaryPaint
        );
    }

    public static void DrawHorizontalGridLine(
        SKCanvas canvas,
        SKRect plotRect,
        float y,
        string label,
        ChartPanelContext context
    )
    {
        canvas.DrawLine(plotRect.Left, y, plotRect.Right, y, context.GridPaint);
        canvas.DrawText(label, plotRect.Left - 10f, y + 4f, SKTextAlign.Right, context.AxisFont, context.MutedPaint);
    }

    public static SKPaint CreateDashedStrokePaint(float dashLength, byte alpha)
    {
        using var dashEffect = SKPathEffect.CreateDash([dashLength, dashLength], 0f);
        return new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.5f,
            Color = CardStatsPalette.ReferenceGold.WithAlpha(alpha),
            PathEffect = dashEffect
        };
    }
}
