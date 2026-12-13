using System.Globalization;
using GitcgSharp.Shared.ImageCreators.CardStats.Abstractions;
using SkiaSharp;

namespace GitcgSkia.ImageCreators.CardStats.Dashboard;

public class DashboardCardStatsImageCreator(
    ImageCacheService imageCacheService
) : ICardStatsImageCreator
{
    private const float PanelHeaderHeight = 52f;
    private const float CharacterRowHeight = 66f;
    private const float UsageRowHeight = 74f;
    private const float PanelBottomPadding = 16f;
    private const float FooterHeight = 38f;

    internal static readonly SKSize CharacterIconSize = new(52f, 52f);
    internal static readonly SKSize ActionCardArtSize = new(38f, 64f);

    public async Task<Stream> CreateImageAsync(
        CardStatsRenderData data,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(data);

        var winRateRows = Math.Max(1, Math.Max(data.BestWinRateCharacters.Count, data.LowestWinRateCharacters.Count));
        var usageRows = Math.Max(1, Math.Max(data.TopUseCharacters.Count, data.TopUseActions.Count));

        var winRatePanelHeight = PanelHeaderHeight + winRateRows * CharacterRowHeight + PanelBottomPadding;
        var usagePanelHeight = PanelHeaderHeight + usageRows * UsageRowHeight + PanelBottomPadding;

        var totalHeight = (int)Math.Ceiling(
            CardStatsSkiaHelpers.OuterPadding +
            CardStatsSkiaHelpers.HeaderHeight +
            CardStatsSkiaHelpers.PanelGap +
            winRatePanelHeight +
            CardStatsSkiaHelpers.PanelGap +
            usagePanelHeight +
            FooterHeight +
            CardStatsSkiaHelpers.OuterPadding
        );

        var allItems = data.BestWinRateCharacters
            .Concat(data.LowestWinRateCharacters)
            .Concat(data.TopUseCharacters)
            .Concat(data.TopUseActions);

        using var icons = await CardStatsSkiaHelpers.LoadDistinctIconsAsync(
            imageCacheService,
            allItems,
            cancellationToken
        );

        using var boldTypeface = await SkAssetsUtils.LoadRobotoBoldFontAsync();
        using var regularTypeface = await SkAssetsUtils.LoadRobotoRegularFontAsync();
        using var fallbackFonts = await SkFallbackFontSet.LoadAsync();
        var typefaces = new SkTypefaceBundle(boldTypeface, regularTypeface, fallbackFonts);

        using var bitmap = new SKBitmap(CardStatsSkiaHelpers.CanvasWidth, totalHeight);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(CardStatsPalette.Background);

        var headerBottom = CardStatsSkiaHelpers.DrawHeaderWithDonut(
            canvas,
            data,
            "DASHBOARD",
            typefaces
        );

        const float panelWidth = (CardStatsSkiaHelpers.CanvasWidth - CardStatsSkiaHelpers.OuterPadding * 2 - CardStatsSkiaHelpers.PanelGap) / 2f;
        const float leftX = CardStatsSkiaHelpers.OuterPadding;
        var rightX = leftX + panelWidth + CardStatsSkiaHelpers.PanelGap;

        var row1Y = headerBottom + CardStatsSkiaHelpers.PanelGap;
        var bestRect = new SKRect(leftX, row1Y, leftX + panelWidth, row1Y + winRatePanelHeight);
        var lowestRect = new SKRect(rightX, row1Y, rightX + panelWidth, row1Y + winRatePanelHeight);

        DrawWinRatePanel(
            canvas,
            bestRect,
            new WinRatePanelSpec("BEST WIN RATE", data.BestWinRateCharacters, data.OverallWinRate, CardStatsPalette.WinGreen),
            icons,
            typefaces
        );

        DrawWinRatePanel(
            canvas,
            lowestRect,
            new WinRatePanelSpec("LOWEST WIN RATE", data.LowestWinRateCharacters, data.OverallWinRate, CardStatsPalette.LossCoral),
            icons,
            typefaces
        );

        var row2Y = row1Y + winRatePanelHeight + CardStatsSkiaHelpers.PanelGap;
        var topCharsRect = new SKRect(leftX, row2Y, leftX + panelWidth, row2Y + usagePanelHeight);
        var topActionsRect = new SKRect(rightX, row2Y, rightX + panelWidth, row2Y + usagePanelHeight);

        DrawUsagePanel(
            canvas,
            topCharsRect,
            new UsagePanelSpec("TOP USED CHARACTERS", data.TopUseCharacters, data.TotalGames, IsCharacterPanel: true, CardStatsPalette.UsageBlue),
            icons,
            typefaces
        );

        DrawUsagePanel(
            canvas,
            topActionsRect,
            new UsagePanelSpec("TOP USED ACTIONS", data.TopUseActions, data.TotalGames, IsCharacterPanel: false, CardStatsPalette.ActionAmber),
            icons,
            typefaces
        );

        CardStatsSkiaHelpers.DrawFooter(
            canvas,
            data,
            row2Y + usagePanelHeight + 24f,
            regularTypeface
        );

        return CardStatsSkiaHelpers.EncodePngToMemoryStream(bitmap);
    }

    private readonly record struct WinRatePanelSpec(
        string Title,
        IReadOnlyList<CardStatRenderItem> Items,
        float OverallWinRate,
        SKColor BarColor
    );

    private readonly record struct UsagePanelSpec(
        string Title,
        IReadOnlyList<CardStatRenderItem> Items,
        int TotalGames,
        bool IsCharacterPanel,
        SKColor BarColor
    );

    private static void DrawWinRatePanel(
        SKCanvas canvas,
        SKRect panelRect,
        WinRatePanelSpec spec,
        LoadedCardIcons icons,
        SkTypefaceBundle typefaces
    )
    {
        var title = spec.Title;
        var items = spec.Items;
        var overallWinRate = spec.OverallWinRate;
        var barColor = spec.BarColor;
        var boldTypeface = typefaces.Bold;
        var regularTypeface = typefaces.Regular;
        var fallbackFonts = typefaces.FallbackFonts;

        CardStatsSkiaHelpers.DrawRoundedPanel(canvas, panelRect, 14f, CardStatsPalette.Surface, CardStatsPalette.Border);

        using var titleFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 18f);
        using var subFont = CardStatsSkiaHelpers.CreateCrispFont(regularTypeface, 13.5f);
        using var rowNameFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 17f);
        using var rowStatFont = CardStatsSkiaHelpers.CreateCrispFont(regularTypeface, 15.5f);
        using var rankFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 15f);

        using var titlePaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextPrimary };
        using var mutedPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextMuted };
        using var secondaryPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextSecondary };
        using var trackPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.Track };
        using var fillPaint = new SKPaint { IsAntialias = true, Color = barColor };

        canvas.DrawText(title, panelRect.Left + 18f, panelRect.Top + 32f, SKTextAlign.Left, titleFont, titlePaint);

        if (items.Count == 0)
        {
            canvas.DrawText(
                "No matching data for current filters.",
                panelRect.Left + 18f,
                panelRect.Top + PanelHeaderHeight + 28f,
                SKTextAlign.Left,
                rowStatFont,
                secondaryPaint
            );
            return;
        }

        var barLeft = panelRect.Left + 278f;
        var barRight = panelRect.Right - 166f;
        var barWidth = barRight - barLeft;

        // Reference line label at header right of bar column
        var refLabel = $"Avg {CardStatsSkiaHelpers.FormatShortWinRate(overallWinRate)}";
        using var refLabelPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.ReferenceGold };
        canvas.DrawText(refLabel, barRight, panelRect.Top + 32f, SKTextAlign.Right, subFont, refLabelPaint);

        // Draw rows
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var rowTop = panelRect.Top + PanelHeaderHeight + i * CharacterRowHeight;
            var centerY = rowTop + CharacterRowHeight / 2f;

            // Subtle alternating strip
            if (i % 2 == 1)
            {
                var stripRect = new SKRect(panelRect.Left + 10f, rowTop + 3f, panelRect.Right - 10f, rowTop + CharacterRowHeight - 3f);
                CardStatsSkiaHelpers.DrawRoundedPanel(canvas, stripRect, 9f, CardStatsPalette.SurfaceElevated.WithAlpha(110));
            }

            // Rank
            canvas.DrawText($"{i + 1}.", panelRect.Left + 18f, centerY + 5.5f, SKTextAlign.Left, rankFont, mutedPaint);

            // Character icon (circular)
            var iconRect = new SKRect(
                panelRect.Left + 46f,
                centerY - CharacterIconSize.Height / 2f,
                panelRect.Left + 46f + CharacterIconSize.Width,
                centerY + CharacterIconSize.Height / 2f
            );
            CardStatsSkiaHelpers.DrawCardIconOrPlaceholder(
                canvas,
                icons.GetIcon(item.IconUrl),
                item.Name,
                iconRect,
                cornerRadius: 10f,
                circular: true,
                typefaces
            );

            // Name
            var nameX = iconRect.Right + 12f;
            var nameMaxWidth = barLeft - nameX - 10f;
            var truncatedName = CardStatsSkiaHelpers.TruncateText(item.Name, rowNameFont, nameMaxWidth, fallbackFonts);
            SkTextFallback.DrawText(canvas, truncatedName, new SKPoint(nameX, centerY + 6f), SKTextAlign.Left, rowNameFont, titlePaint, fallbackFonts);

            // Bar track + fill
            var barRect = new SKRect(barLeft, centerY - 7f, barRight, centerY + 7f);
            canvas.DrawRoundRect(barRect, 7f, 7f, trackPaint);

            var clampedRate = Math.Clamp(item.WinRate, 0f, 1f);
            if (clampedRate > 0f)
            {
                var fillRight = Math.Max(barLeft + 7f, barLeft + barWidth * clampedRate);
                var fillRect = new SKRect(barLeft, centerY - 7f, Math.Min(barRight, fillRight), centerY + 7f);
                canvas.DrawRoundRect(fillRect, 7f, 7f, fillPaint);
            }

            // Value label: 75.00% (15/20)
            var statLabel = $"{CardStatsSkiaHelpers.FormatWinRate(item.WinRate)} ({item.Proficiency}/{item.UseCount})";
            canvas.DrawText(statLabel, panelRect.Right - 18f, centerY + 5.5f, SKTextAlign.Right, rowStatFont, secondaryPaint);
        }

        // Draw overall win-rate vertical dashed reference line across all rows
        var refX = barLeft + barWidth * Math.Clamp(overallWinRate, 0f, 1f);
        var refTop = panelRect.Top + PanelHeaderHeight + 4f;
        var refBottom = panelRect.Top + PanelHeaderHeight + items.Count * CharacterRowHeight - 4f;
        using var dashEffect = SKPathEffect.CreateDash([4f, 4f], 0f);
        using var refLinePaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.5f,
            Color = CardStatsPalette.ReferenceGold.WithAlpha(210),
            PathEffect = dashEffect
        };
        canvas.DrawLine(refX, refTop, refX, refBottom, refLinePaint);
    }

    private static void DrawUsagePanel(
        SKCanvas canvas,
        SKRect panelRect,
        UsagePanelSpec spec,
        LoadedCardIcons icons,
        SkTypefaceBundle typefaces
    )
    {
        var title = spec.Title;
        var items = spec.Items;
        var totalGames = spec.TotalGames;
        var isCharacterPanel = spec.IsCharacterPanel;
        var barColor = spec.BarColor;
        var boldTypeface = typefaces.Bold;
        var regularTypeface = typefaces.Regular;
        var fallbackFonts = typefaces.FallbackFonts;

        CardStatsSkiaHelpers.DrawRoundedPanel(canvas, panelRect, 14f, CardStatsPalette.Surface, CardStatsPalette.Border);

        using var titleFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 18f);
        using var rowNameFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 17f);
        using var rowStatFont = CardStatsSkiaHelpers.CreateCrispFont(regularTypeface, 15.5f);
        using var rankFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 15f);

        using var titlePaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextPrimary };
        using var mutedPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextMuted };
        using var secondaryPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextSecondary };
        using var trackPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.Track };
        using var fillPaint = new SKPaint { IsAntialias = true, Color = barColor };

        canvas.DrawText(title, panelRect.Left + 18f, panelRect.Top + 32f, SKTextAlign.Left, titleFont, titlePaint);

        if (items.Count == 0)
        {
            canvas.DrawText(
                "No data.",
                panelRect.Left + 18f,
                panelRect.Top + PanelHeaderHeight + 28f,
                SKTextAlign.Left,
                rowStatFont,
                secondaryPaint
            );
            return;
        }

        var maxUse = Math.Max(1, items.Max(x => x.UseCount));
        var barLeft = panelRect.Left + 292f;
        var barRight = panelRect.Right - 132f;
        var barWidth = barRight - barLeft;

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var rowTop = panelRect.Top + PanelHeaderHeight + i * UsageRowHeight;
            var centerY = rowTop + UsageRowHeight / 2f;

            if (i % 2 == 1)
            {
                var stripRect = new SKRect(panelRect.Left + 10f, rowTop + 3f, panelRect.Right - 10f, rowTop + UsageRowHeight - 3f);
                CardStatsSkiaHelpers.DrawRoundedPanel(canvas, stripRect, 9f, CardStatsPalette.SurfaceElevated.WithAlpha(110));
            }

            canvas.DrawText($"{i + 1}.", panelRect.Left + 18f, centerY + 5.5f, SKTextAlign.Left, rankFont, mutedPaint);

            // Character icons stay circular (52x52); Action cards keep portrait rectangular aspect ratio (38x64)
            SKRect iconRect;
            if (isCharacterPanel)
            {
                iconRect = new SKRect(
                    panelRect.Left + 46f,
                    centerY - CharacterIconSize.Height / 2f,
                    panelRect.Left + 46f + CharacterIconSize.Width,
                    centerY + CharacterIconSize.Height / 2f
                );
            }
            else
            {
                var actionX = panelRect.Left + 46f + (CharacterIconSize.Width - ActionCardArtSize.Width) / 2f;
                iconRect = new SKRect(
                    actionX,
                    centerY - ActionCardArtSize.Height / 2f,
                    actionX + ActionCardArtSize.Width,
                    centerY + ActionCardArtSize.Height / 2f
                );
            }

            CardStatsSkiaHelpers.DrawCardIconOrPlaceholder(
                canvas,
                icons.GetIcon(item.IconUrl),
                item.Name,
                iconRect,
                cornerRadius: 4f,
                circular: isCharacterPanel,
                typefaces
            );

            var nameX = panelRect.Left + 46f + CharacterIconSize.Width + 12f;
            var nameMaxWidth = barLeft - nameX - 10f;
            var truncatedName = CardStatsSkiaHelpers.TruncateText(item.Name, rowNameFont, nameMaxWidth, fallbackFonts);
            SkTextFallback.DrawText(canvas, truncatedName, new SKPoint(nameX, centerY + 6f), SKTextAlign.Left, rowNameFont, titlePaint, fallbackFonts);

            var barRect = new SKRect(barLeft, centerY - 7f, barRight, centerY + 7f);
            canvas.DrawRoundRect(barRect, 7f, 7f, trackPaint);

            var ratio = Math.Clamp((float)item.UseCount / maxUse, 0f, 1f);
            if (ratio > 0f)
            {
                var fillRight = Math.Max(barLeft + 7f, barLeft + barWidth * ratio);
                var fillRect = new SKRect(barLeft, centerY - 7f, Math.Min(barRight, fillRight), centerY + 7f);
                canvas.DrawRoundRect(fillRect, 7f, 7f, fillPaint);
            }

            string statLabel;
            if (isCharacterPanel && totalGames > 0)
            {
                var pickShare = (float)item.UseCount / totalGames;
                statLabel = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{item.UseCount} ({CardStatsSkiaHelpers.FormatShortWinRate(pickShare)})"
                );
            }
            else
            {
                statLabel = $"{item.UseCount} uses";
            }

            canvas.DrawText(statLabel, panelRect.Right - 18f, centerY + 5.5f, SKTextAlign.Right, rowStatFont, secondaryPaint);
        }
    }
}
