using System.Globalization;
using GitcgSharp.Shared.ImageCreators.MatchTracking.Abstractions;
using GitcgSkia.ImageCreators.CardStats;
using SkiaSharp;

namespace GitcgSkia.ImageCreators.MatchTracking;

public class MatchStatsOverviewImageCreator(
    ImageCacheService imageCacheService
) : IMatchStatsOverviewImageCreator
{
    private const float RecentFormPanelHeight = 108f;
    private const float PanelHeaderHeight = 48f;
    private const float ModeRowHeight = 56f;
    private const float LineupRowHeight = 72f;
    private const float PanelBottomPadding = 16f;
    private const float FooterHeight = 36f;

    public async Task<Stream> CreateImageAsync(
        MatchStatsOverviewRenderData data,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(data);

        var modes = data.ModeStats.Take(5).ToArray();
        var lineups = data.TopLineups.Take(4).ToArray();

        var iconUrls = lineups
            .SelectMany(l => l.Characters)
            .Select(c => c.IconUrl);

        using var icons = await CardStatsSkiaHelpers.LoadDistinctIconsAsync(
            imageCacheService,
            iconUrls,
            cancellationToken
        );

        var modeContentHeight = Math.Max(1, modes.Length) * ModeRowHeight;
        var lineupContentHeight = Math.Max(1, lineups.Length) * LineupRowHeight;
        var lowerPanelHeight = PanelHeaderHeight + Math.Max(modeContentHeight, lineupContentHeight) + PanelBottomPadding;

        var totalHeight = (int)Math.Ceiling(
            CardStatsSkiaHelpers.OuterPadding +
            CardStatsSkiaHelpers.HeaderHeight +
            CardStatsSkiaHelpers.PanelGap +
            RecentFormPanelHeight +
            CardStatsSkiaHelpers.PanelGap +
            lowerPanelHeight +
            FooterHeight +
            CardStatsSkiaHelpers.OuterPadding
        );

        using var boldTypeface = await SkAssetsUtils.LoadRobotoBoldFontAsync();
        using var regularTypeface = await SkAssetsUtils.LoadRobotoRegularFontAsync();
        using var fallbackFonts = await SkFallbackFontSet.LoadAsync();

        using var bitmap = new SKBitmap(CardStatsSkiaHelpers.CanvasWidth, totalHeight);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(CardStatsPalette.Background);

        var headerBottom = DrawHeader(canvas, data, boldTypeface, regularTypeface, fallbackFonts);

        const float fullWidth = CardStatsSkiaHelpers.CanvasWidth - (CardStatsSkiaHelpers.OuterPadding * 2);
        var formTop = headerBottom + CardStatsSkiaHelpers.PanelGap;
        var formRect = new SKRect(CardStatsSkiaHelpers.OuterPadding, formTop, CardStatsSkiaHelpers.OuterPadding + fullWidth, formTop + RecentFormPanelHeight);
        DrawRecentFormPanel(canvas, formRect, data, boldTypeface, regularTypeface);

        var lowerTop = formRect.Bottom + CardStatsSkiaHelpers.PanelGap;
        var halfWidth = (fullWidth - CardStatsSkiaHelpers.PanelGap) / 2f;
        var modesRect = new SKRect(CardStatsSkiaHelpers.OuterPadding, lowerTop, CardStatsSkiaHelpers.OuterPadding + halfWidth, lowerTop + lowerPanelHeight);
        var lineupsRect = new SKRect(modesRect.Right + CardStatsSkiaHelpers.PanelGap, lowerTop, CardStatsSkiaHelpers.OuterPadding + fullWidth, lowerTop + lowerPanelHeight);

        DrawModesPanel(canvas, modesRect, modes, boldTypeface, regularTypeface, fallbackFonts);
        DrawTopLineupsPanel(canvas, lineupsRect, lineups, icons, boldTypeface, regularTypeface, fallbackFonts);

        using var footerFont = CardStatsSkiaHelpers.CreateCrispFont(regularTypeface, 14f);
        using var footerPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextMuted };
        canvas.DrawText(
            "Use the buttons below to switch between Overview, Lineups, Characters, and Matchups or adjust timeframe.",
            CardStatsSkiaHelpers.OuterPadding + 4f,
            lowerTop + lowerPanelHeight + 24f,
            SKTextAlign.Left,
            footerFont,
            footerPaint
        );

        return CardStatsSkiaHelpers.EncodePngToMemoryStream(bitmap);
    }

    private static float DrawHeader(
        SKCanvas canvas,
        MatchStatsOverviewRenderData data,
        SKTypeface boldTypeface,
        SKTypeface regularTypeface,
        SkFallbackFontSet fallbackFonts
    )
    {
        var headerRect = new SKRect(
            CardStatsSkiaHelpers.OuterPadding,
            CardStatsSkiaHelpers.OuterPadding,
            CardStatsSkiaHelpers.CanvasWidth - CardStatsSkiaHelpers.OuterPadding,
            CardStatsSkiaHelpers.OuterPadding + CardStatsSkiaHelpers.HeaderHeight
        );
        CardStatsSkiaHelpers.DrawRoundedPanel(canvas, headerRect, 18f, CardStatsPalette.Surface, CardStatsPalette.Border);

        var stripeRect = new SKRect(headerRect.Left, headerRect.Top + 16f, headerRect.Left + 6f, headerRect.Bottom - 16f);
        using (var stripePaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.AccentPurple })
        {
            canvas.DrawRoundRect(stripeRect, 3f, 3f, stripePaint);
        }

        var leftX = headerRect.Left + 28f;
        var donutCenterX = headerRect.Right - 108f;
        var donutCenterY = headerRect.MidY;
        var textMaxWidth = donutCenterX - 96f - leftX;

        using var titleFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 28f);
        using var tagFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 12.5f);
        using var labelFont = CardStatsSkiaHelpers.CreateCrispFont(regularTypeface, 15f);
        using var valueFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 19.5f);

        using var primaryPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextPrimary };
        using var secondaryPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextSecondary };
        using var accentPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.AccentPurpleLight };

        const string title = "TRACKED MATCH STATS";
        canvas.DrawText(title, leftX, headerRect.Top + 42f, SKTextAlign.Left, titleFont, primaryPaint);

        var titleWidth = titleFont.MeasureText(title);
        const string tag = "OVERVIEW";
        var pillWidth = tagFont.MeasureText(tag) + 22f;
        var pillX = leftX + titleWidth + 14f;
        if (pillX + pillWidth < donutCenterX - 90f)
        {
            var pillRect = new SKRect(pillX, headerRect.Top + 20f, pillX + pillWidth, headerRect.Top + 44f);
            CardStatsSkiaHelpers.DrawRoundedPanel(canvas, pillRect, 12f, CardStatsPalette.SurfaceElevated, CardStatsPalette.AccentPurple, 1.2f);
            canvas.DrawText(tag, pillRect.MidX, pillRect.Top + 16.5f, SKTextAlign.Center, tagFont, accentPaint);
        }

        var metaText = CardStatsSkiaHelpers.TruncateText(
            $"UID: {data.Uid} ({data.Region})   |   Scope: {data.ScopeText}",
            labelFont,
            textMaxWidth,
            fallbackFonts
        );
        SkTextFallback.DrawText(canvas, metaText, leftX, headerRect.Top + 72f, SKTextAlign.Left, labelFont, secondaryPaint, fallbackFonts);

        var kpiY = headerRect.Top + 92f;
        const float kpiHeight = 50f;
        const float kpiGap = 12f;
        var kpiWidth = (textMaxWidth - (kpiGap * 3)) / 4f;

        var streakText = data.CurrentStreakCount > 0
            ? $"{(data.IsCurrentWinStreak ? "W" : "L")}{data.CurrentStreakCount}"
            : "-";
        var streakColor = data.CurrentStreakCount == 0
            ? CardStatsPalette.TextSecondary
            : data.IsCurrentWinStreak
                ? CardStatsPalette.WinGreen
                : CardStatsPalette.LossCoral;

        CardStatsSkiaHelpers.DrawKpiMiniCard(
            canvas,
            new SKRect(leftX, kpiY, leftX + kpiWidth, kpiY + kpiHeight),
            "GAMES",
            data.TotalGames.ToString(CultureInfo.InvariantCulture),
            CardStatsPalette.UsageBlue,
            labelFont,
            valueFont
        );
        CardStatsSkiaHelpers.DrawKpiMiniCard(
            canvas,
            new SKRect(leftX + kpiWidth + kpiGap, kpiY, leftX + (kpiWidth * 2) + kpiGap, kpiY + kpiHeight),
            "W / L",
            $"{data.TotalWins}W - {data.TotalLosses}L",
            CardStatsPalette.WinGreen,
            labelFont,
            valueFont
        );
        CardStatsSkiaHelpers.DrawKpiMiniCard(
            canvas,
            new SKRect(leftX + ((kpiWidth + kpiGap) * 2), kpiY, leftX + (kpiWidth * 3) + (kpiGap * 2), kpiY + kpiHeight),
            "STREAK",
            streakText,
            streakColor,
            labelFont,
            valueFont
        );
        CardStatsSkiaHelpers.DrawKpiMiniCard(
            canvas,
            new SKRect(leftX + ((kpiWidth + kpiGap) * 3), kpiY, leftX + (kpiWidth * 4) + (kpiGap * 3), kpiY + kpiHeight),
            "BEST / WORST",
            $"W{data.BestWinStreak} / L{data.WorstLossStreak}",
            CardStatsPalette.AccentPurpleLight,
            labelFont,
            valueFont
        );

        CardStatsSkiaHelpers.DrawWinRateDonut(canvas, donutCenterX, donutCenterY, 54f, data.OverallWinRate, boldTypeface, regularTypeface);

        return headerRect.Bottom;
    }

    private static void DrawRecentFormPanel(
        SKCanvas canvas,
        SKRect rect,
        MatchStatsOverviewRenderData data,
        SKTypeface boldTypeface,
        SKTypeface regularTypeface
    )
    {
        CardStatsSkiaHelpers.DrawRoundedPanel(canvas, rect, 16f, CardStatsPalette.Surface, CardStatsPalette.Border);

        using var headerFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 16f);
        using var subFont = CardStatsSkiaHelpers.CreateCrispFont(regularTypeface, 14f);
        using var blockFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 15f);
        using var headerPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextPrimary };
        using var subPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextSecondary };

        var count = data.RecentResults.Count;
        canvas.DrawText($"RECENT FORM (LAST {count})", rect.Left + 20f, rect.Top + 31f, SKTextAlign.Left, headerFont, headerPaint);

        if (count == 0)
        {
            canvas.DrawText("No recent matches available.", rect.Left + 20f, rect.Top + 68f, SKTextAlign.Left, subFont, subPaint);
            return;
        }

        var wins = data.RecentResults.Count(x => x);
        var losses = count - wins;
        var recentRate = (float)wins / count;
        canvas.DrawText(
            $"{wins}W / {losses}L  ({CardStatsSkiaHelpers.FormatWinRate(recentRate)})  •  Oldest to Newest",
            rect.Right - 20f,
            rect.Top + 31f,
            SKTextAlign.Right,
            subFont,
            subPaint
        );

        var barLeft = rect.Left + 20f;
        var barWidth = rect.Width - 40f;
        const float gap = 10f;
        var slotCount = Math.Max(10, count);
        var boxWidth = (barWidth - (gap * (slotCount - 1))) / slotCount;
        var boxTop = rect.Top + 48f;
        const float boxHeight = 40f;

        for (var i = 0; i < count; i++)
        {
            var isWin = data.RecentResults[i];
            var boxColor = isWin ? CardStatsPalette.WinGreen : CardStatsPalette.LossCoral;
            var x = barLeft + (i * (boxWidth + gap));
            var boxRect = new SKRect(x, boxTop, x + boxWidth, boxTop + boxHeight);
            CardStatsSkiaHelpers.DrawRoundedPanel(canvas, boxRect, 10f, boxColor.WithAlpha(35), boxColor, 1.4f);

            using var textPaint = new SKPaint { IsAntialias = true, Color = boxColor };
            canvas.DrawText(isWin ? "W" : "L", boxRect.MidX, boxRect.MidY + 5.5f, SKTextAlign.Center, blockFont, textPaint);
        }
    }

    private static void DrawModesPanel(
        SKCanvas canvas,
        SKRect rect,
        IReadOnlyList<MatchStatsModeItem> modes,
        SKTypeface boldTypeface,
        SKTypeface regularTypeface,
        SkFallbackFontSet fallbackFonts
    )
    {
        CardStatsSkiaHelpers.DrawRoundedPanel(canvas, rect, 16f, CardStatsPalette.Surface, CardStatsPalette.Border);

        using var headerFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 16f);
        using var nameFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 14.5f);
        using var subFont = CardStatsSkiaHelpers.CreateCrispFont(regularTypeface, 13.5f);
        using var headerPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextPrimary };
        using var subPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextSecondary };

        canvas.DrawText("BY MODE", rect.Left + 20f, rect.Top + 31f, SKTextAlign.Left, headerFont, headerPaint);

        if (modes.Count == 0)
        {
            canvas.DrawText("Filtered to a single mode or no mode breakdown available.", rect.Left + 20f, rect.Top + 76f, SKTextAlign.Left, subFont, subPaint);
            return;
        }

        var rowTop = rect.Top + PanelHeaderHeight;
        for (var i = 0; i < modes.Count; i++)
        {
            var mode = modes[i];
            var y = rowTop + (i * ModeRowHeight);
            var rowRect = new SKRect(rect.Left + 16f, y, rect.Right - 16f, y + ModeRowHeight - 8f);
            CardStatsSkiaHelpers.DrawRoundedPanel(canvas, rowRect, 10f, CardStatsPalette.SurfaceElevated, CardStatsPalette.Border, 1f);

            var modeTitle = CardStatsSkiaHelpers.TruncateText(mode.MatchType, nameFont, rowRect.Width * 0.52f, fallbackFonts);
            SkTextFallback.DrawText(canvas, modeTitle, rowRect.Left + 14f, rowRect.Top + 21f, SKTextAlign.Left, nameFont, headerPaint, fallbackFonts);

            var statsText = $"{mode.Games} games  •  {mode.Wins}W/{mode.Games - mode.Wins}L  ({CardStatsSkiaHelpers.FormatWinRate(mode.WinRate)})";
            canvas.DrawText(statsText, rowRect.Right - 14f, rowRect.Top + 21f, SKTextAlign.Right, subFont, subPaint);

            var trackRect = new SKRect(rowRect.Left + 14f, rowRect.Bottom - 13f, rowRect.Right - 14f, rowRect.Bottom - 7f);
            CardStatsSkiaHelpers.DrawRoundedPanel(canvas, trackRect, 3f, CardStatsPalette.Track);

            var fillWidth = Math.Max(4f, trackRect.Width * Math.Clamp(mode.WinRate, 0f, 1f));
            var fillColor = mode.WinRate >= 0.55f
                ? CardStatsPalette.WinGreen
                : mode.WinRate >= 0.45f
                    ? CardStatsPalette.ActionAmber
                    : CardStatsPalette.LossCoral;
            var fillRect = new SKRect(trackRect.Left, trackRect.Top, trackRect.Left + fillWidth, trackRect.Bottom);
            CardStatsSkiaHelpers.DrawRoundedPanel(canvas, fillRect, 3f, fillColor);
        }
    }

    private static void DrawTopLineupsPanel(
        SKCanvas canvas,
        SKRect rect,
        IReadOnlyList<MatchStatsLineupItem> lineups,
        LoadedCardIcons icons,
        SKTypeface boldTypeface,
        SKTypeface regularTypeface,
        SkFallbackFontSet fallbackFonts
    )
    {
        CardStatsSkiaHelpers.DrawRoundedPanel(canvas, rect, 16f, CardStatsPalette.Surface, CardStatsPalette.Border);

        using var headerFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 16f);
        using var nameFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 14f);
        using var subFont = CardStatsSkiaHelpers.CreateCrispFont(regularTypeface, 13f);
        using var headerPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextPrimary };
        using var subPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextSecondary };

        canvas.DrawText("MOST PLAYED LINEUPS", rect.Left + 20f, rect.Top + 31f, SKTextAlign.Left, headerFont, headerPaint);

        if (lineups.Count == 0)
        {
            canvas.DrawText("No complete 3-character lineups recorded.", rect.Left + 20f, rect.Top + 76f, SKTextAlign.Left, subFont, subPaint);
            return;
        }

        var rowTop = rect.Top + PanelHeaderHeight;
        const float iconSize = 42f;
        const float iconGap = 6f;

        for (var i = 0; i < lineups.Count; i++)
        {
            var lineup = lineups[i];
            var y = rowTop + (i * LineupRowHeight);
            var rowRect = new SKRect(rect.Left + 16f, y, rect.Right - 16f, y + LineupRowHeight - 8f);
            CardStatsSkiaHelpers.DrawRoundedPanel(canvas, rowRect, 10f, CardStatsPalette.SurfaceElevated, CardStatsPalette.Border, 1f);

            var iconTop = rowRect.MidY - (iconSize / 2f);
            var iconX = rowRect.Left + 12f;

            for (var c = 0; c < Math.Min(3, lineup.Characters.Count); c++)
            {
                var ch = lineup.Characters[c];
                var iconRect = new SKRect(iconX, iconTop, iconX + iconSize, iconTop + iconSize);
                var charName = string.IsNullOrWhiteSpace(ch.Name) ? $"#{ch.CardId}" : ch.Name;
                CardStatsSkiaHelpers.DrawCardIconOrPlaceholder(
                    canvas,
                    icons.GetIcon(ch.IconUrl),
                    charName,
                    iconRect,
                    cornerRadius: 8f,
                    circular: true,
                    boldTypeface,
                    fallbackFonts
                );
                iconX += iconSize + iconGap;
            }

            var textLeft = iconX + 8f;
            var rightEdge = rowRect.Right - 14f;
            var wrText = CardStatsSkiaHelpers.FormatWinRate(lineup.WinRate);
            var wrColor = lineup.WinRate >= 0.5f ? CardStatsPalette.WinGreen : CardStatsPalette.LossCoral;
            using var wrPaint = new SKPaint { IsAntialias = true, Color = wrColor };
            var wrWidth = nameFont.MeasureText(wrText);

            var namesText = string.Join(" / ", lineup.Characters.Select(c => string.IsNullOrWhiteSpace(c.Name) ? $"#{c.CardId}" : c.Name));
            var truncatedNames = CardStatsSkiaHelpers.TruncateText(namesText, nameFont, rightEdge - textLeft - wrWidth - 16f, fallbackFonts);
            SkTextFallback.DrawText(canvas, truncatedNames, textLeft, rowRect.Top + 26f, SKTextAlign.Left, nameFont, headerPaint, fallbackFonts);
            canvas.DrawText(wrText, rightEdge, rowRect.Top + 26f, SKTextAlign.Right, nameFont, wrPaint);

            var detailText = $"{lineup.Games} games  •  {lineup.Wins}W / {lineup.Games - lineup.Wins}L";
            canvas.DrawText(detailText, textLeft, rowRect.Top + 47f, SKTextAlign.Left, subFont, subPaint);
        }
    }
}
