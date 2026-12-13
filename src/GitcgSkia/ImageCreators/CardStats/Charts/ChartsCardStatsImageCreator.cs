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
        using var fallbackFonts = await SkFallbackFontSet.LoadAsync();
        var typefaces = new ChartTypefaces(boldTypeface, regularTypeface, fallbackFonts);

        using var bitmap = new SKBitmap(CardStatsSkiaHelpers.CanvasWidth, CanvasHeight);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(CardStatsPalette.Background);

        var headerBottom = CardStatsSkiaHelpers.DrawHeaderWithDonut(
            canvas,
            data,
            "ANALYTICS",
            boldTypeface,
            regularTypeface,
            fallbackFonts
        );

        const float panelLeft = CardStatsSkiaHelpers.OuterPadding;
        const float panelWidth = CardStatsSkiaHelpers.CanvasWidth - (CardStatsSkiaHelpers.OuterPadding * 2);

        var scatterTop = headerBottom + CardStatsSkiaHelpers.PanelGap;
        var scatterRect = new SKRect(panelLeft, scatterTop, panelLeft + panelWidth, scatterTop + ScatterPanelHeight);
        MetaMatrixPanelRenderer.Draw(
            canvas,
            scatterRect,
            new MetaMatrixInput(scatterChars, data.OverallWinRate, icons),
            typefaces
        );

        var trendTop = scatterRect.Bottom + CardStatsSkiaHelpers.PanelGap;
        var trendRect = new SKRect(panelLeft, trendTop, panelLeft + panelWidth, trendTop + TrendPanelHeight);
        TrendPanelRenderer.Draw(
            canvas,
            trendRect,
            new TrendPlotData(data.SnapshotTrend, data.IsIntervalTrend, data.OverallWinRate),
            typefaces
        );

        CardStatsSkiaHelpers.DrawFooter(
            canvas,
            data,
            trendRect.Bottom + 24f,
            regularTypeface
        );

        return CardStatsSkiaHelpers.EncodePngToMemoryStream(bitmap);
    }
}
