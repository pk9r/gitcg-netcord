using GitcgSharp.Shared.ImageCreators.MatchTracking.Abstractions;
using GitcgSkia.ImageCreators.CardStats;
using SkiaSharp;

namespace GitcgSkia.ImageCreators.MatchTracking;

public class MatchCardImageCreator(
    ImageCacheService imageCacheService
) : IMatchCardImageCreator
{
    private const int CanvasWidth = 1100;
    private const int CanvasHeight = 350;
    private const float OuterPadding = 22f;
    private const float HeaderBarHeight = 62f;
    private const float TeamGap = 58f;
    private const float AvatarSize = 96f;

    public async Task<Stream> CreateImageAsync(
        MatchCardRenderData data,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(data);

        var iconUrls = data.SelfLineup
            .Concat(data.OppositeLineup)
            .Select(x => x.IconUrl);

        using var icons = await CardStatsSkiaHelpers.LoadDistinctIconsAsync(
            imageCacheService,
            iconUrls,
            cancellationToken
        );

        using var boldTypeface = await SkAssetsUtils.LoadRobotoBoldFontAsync();
        using var regularTypeface = await SkAssetsUtils.LoadRobotoRegularFontAsync();
        using var fallbackFonts = await SkFallbackFontSet.LoadAsync();
        var typefaces = new SkTypefaceBundle(boldTypeface, regularTypeface, fallbackFonts);

        using var bitmap = new SKBitmap(CanvasWidth, CanvasHeight);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(CardStatsPalette.Background);

        var cardRect = new SKRect(OuterPadding, OuterPadding, CanvasWidth - OuterPadding, CanvasHeight - OuterPadding);
        var outcomeColor = data.IsWin ? CardStatsPalette.WinGreen : CardStatsPalette.LossCoral;
        CardStatsSkiaHelpers.DrawRoundedPanel(canvas, cardRect, 18f, CardStatsPalette.Surface, CardStatsPalette.Border);

        var stripeRect = new SKRect(cardRect.Left, cardRect.Top + 16f, cardRect.Left + 6f, cardRect.Bottom - 16f);
        using (var stripePaint = new SKPaint { IsAntialias = true, Color = outcomeColor })
        {
            canvas.DrawRoundRect(stripeRect, 3f, 3f, stripePaint);
        }

        DrawHeader(canvas, cardRect, data, outcomeColor, typefaces);

        var bodyTop = cardRect.Top + HeaderBarHeight + 16f;
        var bodyBottom = cardRect.Bottom - 18f;
        var bodyLeft = cardRect.Left + 24f;
        var bodyRight = cardRect.Right - 24f;
        var teamWidth = (bodyRight - bodyLeft - TeamGap) / 2f;

        var selfRect = new SKRect(bodyLeft, bodyTop, bodyLeft + teamWidth, bodyBottom);
        var oppRect = new SKRect(bodyRight - teamWidth, bodyTop, bodyRight, bodyBottom);

        DrawTeamPanel(canvas, selfRect, new TeamPanelData("YOU", data.SelfName, data.SelfLineup, CardStatsPalette.UsageBlue), icons, typefaces);
        DrawTeamPanel(canvas, oppRect, new TeamPanelData("OPPONENT", data.OppositeName, data.OppositeLineup, CardStatsPalette.AccentPurpleLight), icons, typefaces);
        DrawVsBadge(canvas, (selfRect.Right + oppRect.Left) / 2f, (bodyTop + bodyBottom) / 2f, boldTypeface);

        return CardStatsSkiaHelpers.EncodePngToMemoryStream(bitmap);
    }

    private readonly record struct TeamPanelData(
        string RoleLabel,
        string PlayerName,
        IReadOnlyList<MatchCardCharacterItem> Lineup,
        SKColor RoleColor
    );

    private static void DrawHeader(
        SKCanvas canvas,
        SKRect cardRect,
        MatchCardRenderData data,
        SKColor outcomeColor,
        SkTypefaceBundle typefaces
    )
    {
        var boldTypeface = typefaces.Bold;
        var regularTypeface = typefaces.Regular;
        var fallbackFonts = typefaces.FallbackFonts;
        var leftX = cardRect.Left + 24f;
        var rightX = cardRect.Right - 24f;
        var headerBottom = cardRect.Top + HeaderBarHeight;

        using var dividerPaint = new SKPaint
        {
            IsAntialias = true,
            StrokeWidth = 1f,
            Color = CardStatsPalette.Border
        };
        canvas.DrawLine(leftX, headerBottom, rightX, headerBottom, dividerPaint);

        using var badgeFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 14f);
        using var titleFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 23f);
        using var metaFont = CardStatsSkiaHelpers.CreateCrispFont(regularTypeface, 13.5f);
        using var pillFont = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 12f);

        using var outcomeTextPaint = new SKPaint { IsAntialias = true, Color = outcomeColor };
        using var primaryPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextPrimary };
        using var mutedPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextSecondary };

        var outcomeText = data.IsWin ? "VICTORY" : "DEFEAT";
        var outcomeWidth = badgeFont.MeasureText(outcomeText) + 28f;
        var outcomeRect = new SKRect(leftX, cardRect.Top + 17f, leftX + outcomeWidth, cardRect.Top + 47f);
        CardStatsSkiaHelpers.DrawRoundedPanel(canvas, outcomeRect, 14f, outcomeColor.WithAlpha(35), outcomeColor, 1.4f);
        canvas.DrawText(outcomeText, outcomeRect.MidX, outcomeRect.Top + 20f, SKTextAlign.Center, badgeFont, outcomeTextPaint);

        var statsText = !data.IsWhitelistedMode
            ? "MODE EXCLUDED"
            : data.IsStatsIncluded
                ? "STATS INCLUDED"
                : "STATS EXCLUDED";
        var statsColor = data.IsStatsIncluded ? CardStatsPalette.UsageBlue : CardStatsPalette.TextMuted;
        var statsWidth = pillFont.MeasureText(statsText) + 22f;
        var statsRect = new SKRect(rightX - statsWidth, cardRect.Top + 18f, rightX, cardRect.Top + 44f);
        CardStatsSkiaHelpers.DrawRoundedPanel(canvas, statsRect, 12f, statsColor.WithAlpha(30), statsColor, 1.2f);
        using var statsPaint = new SKPaint { IsAntialias = true, Color = statsColor };
        canvas.DrawText(statsText, statsRect.MidX, statsRect.Top + 17f, SKTextAlign.Center, pillFont, statsPaint);

        var metaText = $"{data.TimestampText}  |  UID {data.Uid}";
        var metaWidth = SkTextFallback.MeasureText(metaText, metaFont, fallbackFonts);
        var modeLeft = outcomeRect.Right + 16f;
        var modeMaxWidth = statsRect.Left - metaWidth - modeLeft - 24f;
        var modeTitle = CardStatsSkiaHelpers.TruncateText(
            string.IsNullOrWhiteSpace(data.MatchType) ? "TCG Match" : data.MatchType,
            titleFont,
            Math.Max(120f, modeMaxWidth),
            fallbackFonts
        );
        SkTextFallback.DrawText(canvas, modeTitle, new SKPoint(modeLeft, cardRect.Top + 40f), SKTextAlign.Left, titleFont, primaryPaint, fallbackFonts);
        SkTextFallback.DrawText(canvas, metaText, new SKPoint(statsRect.Left - 14f, cardRect.Top + 37f), SKTextAlign.Right, metaFont, mutedPaint, fallbackFonts);
    }

    private static void DrawTeamPanel(
        SKCanvas canvas,
        SKRect rect,
        TeamPanelData team,
        LoadedCardIcons icons,
        SkTypefaceBundle typefaces
    )
    {
        CardStatsSkiaHelpers.DrawRoundedPanel(canvas, rect, 14f, CardStatsPalette.SurfaceElevated, CardStatsPalette.Border, 1f);

        using var roleFont = CardStatsSkiaHelpers.CreateCrispFont(typefaces.Bold, 11.5f);
        using var nameFont = CardStatsSkiaHelpers.CreateCrispFont(typefaces.Bold, 18.5f);
        using var charFont = CardStatsSkiaHelpers.CreateCrispFont(typefaces.Regular, 13.5f);

        using var rolePaint = new SKPaint { IsAntialias = true, Color = team.RoleColor };
        using var namePaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextPrimary };
        using var charPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.TextSecondary };

        var headerY = rect.Top + 26f;
        var roleWidth = roleFont.MeasureText(team.RoleLabel) + 16f;
        var roleRect = new SKRect(rect.Left + 14f, rect.Top + 10f, rect.Left + 14f + roleWidth, rect.Top + 31f);
        CardStatsSkiaHelpers.DrawRoundedPanel(canvas, roleRect, 8f, team.RoleColor.WithAlpha(35), team.RoleColor, 1f);
        canvas.DrawText(team.RoleLabel, roleRect.MidX, roleRect.Top + 14.5f, SKTextAlign.Center, roleFont, rolePaint);

        var safeName = string.IsNullOrWhiteSpace(team.PlayerName) ? "Unknown Player" : team.PlayerName;
        var truncatedPlayer = CardStatsSkiaHelpers.TruncateText(safeName, nameFont, rect.Right - roleRect.Right - 24f, typefaces.FallbackFonts);
        SkTextFallback.DrawText(canvas, truncatedPlayer, new SKPoint(roleRect.Right + 10f, headerY + 1f), SKTextAlign.Left, nameFont, namePaint, typefaces.FallbackFonts);

        const int slotCount = 3;
        var innerLeft = rect.Left + 16f;
        var innerWidth = rect.Width - 32f;
        var slotStep = innerWidth / slotCount;
        var avatarTop = rect.Top + 44f;

        for (var i = 0; i < slotCount; i++)
        {
            var item = i < team.Lineup.Count ? team.Lineup[i] : null;
            var slotCenterX = innerLeft + (slotStep * i) + (slotStep / 2f);
            var avatarRect = new SKRect(
                slotCenterX - (AvatarSize / 2f),
                avatarTop,
                slotCenterX + (AvatarSize / 2f),
                avatarTop + AvatarSize
            );

            var displayCharName = item != null && !string.IsNullOrWhiteSpace(item.Name)
                ? item.Name
                : item is { CardId: > 0 }
                    ? $"Card #{item.CardId}"
                    : "Unknown";

            var bitmap = item != null ? icons.GetIcon(item.IconUrl) : null;
            CardStatsSkiaHelpers.DrawCardIconOrPlaceholder(
                canvas,
                bitmap,
                displayCharName,
                avatarRect,
                cornerRadius: 12f,
                circular: true,
                typefaces
            );

            var labelText = CardStatsSkiaHelpers.TruncateText(displayCharName, charFont, slotStep - 8f, typefaces.FallbackFonts);
            SkTextFallback.DrawText(canvas, labelText, new SKPoint(slotCenterX, avatarRect.Bottom + 20f), SKTextAlign.Center, charFont, charPaint, typefaces.FallbackFonts);
        }
    }

    private static void DrawVsBadge(SKCanvas canvas, float cx, float cy, SKTypeface boldTypeface)
    {
        const float radius = 21f;
        using var fillPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.SurfaceElevated };
        using var borderPaint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.6f,
            Color = CardStatsPalette.AccentPurple
        };
        using var font = CardStatsSkiaHelpers.CreateCrispFont(boldTypeface, 15f);
        using var textPaint = new SKPaint { IsAntialias = true, Color = CardStatsPalette.AccentPurpleLight };

        canvas.DrawCircle(cx, cy, radius, fillPaint);
        canvas.DrawCircle(cx, cy, radius, borderPaint);
        canvas.DrawText("VS", cx, cy + 5.5f, SKTextAlign.Center, font, textPaint);
    }
}
