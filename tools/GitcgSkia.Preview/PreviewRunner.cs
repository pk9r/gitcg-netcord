using System.Diagnostics;
using GitcgSharp.Shared.ImageCreators.CardStats.Abstractions;
using GitcgSkia.Extensions;
using GitcgSkia.ImageCreators.CardStats.Charts;
using GitcgSkia.ImageCreators.CardStats.Dashboard;
using GitcgSkia.ImageCreators.Deck.GameBackground;
using GitcgSkia.ImageCreators.Deck.Genshincards;
using GitcgSkia.ImageCreators.Deck.Simplest;
using GitcgSkia.ImageCreators.MatchTracking;
using GitcgSkia.Preview.Fixtures;
using HoyolabHttpClient;
using HoyolabHttpClient.Configuration;
using HoyolabHttpClient.Models;
using HoyolabHttpClient.Models.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SkiaSharp;

namespace GitcgSkia.Preview;

public sealed record PreviewScenario(
    string FileName,
    string CreatorKey,
    string ScenarioName,
    string Description,
    Func<IServiceProvider, Task<Stream>> RenderAsync
);

public static class PreviewRunner
{
    public static async Task<int> RunAsync(
        PreviewCliOptions options,
        TextWriter stdout,
        TextWriter stderr,
        CancellationToken cancellationToken = default
    )
    {
        if (options.ShowHelp)
        {
            await stdout.WriteLineAsync(PreviewCliOptions.GetUsageText());
            return 0;
        }

        Directory.CreateDirectory(options.OutputDirectory);

        if (options.LiveSharingCode is not null)
        {
            return await RunLiveDeckPreviewAsync(options, stdout, stderr, cancellationToken);
        }

        return await RunOfflinePreviewAsync(options, stdout, stderr, cancellationToken);
    }

    private static async Task<int> RunOfflinePreviewAsync(
        PreviewCliOptions options,
        TextWriter stdout,
        TextWriter stderr,
        CancellationToken cancellationToken
    )
    {
        using var handler = new SyntheticIconHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        var services = new ServiceCollection();
        services.AddHybridCache();
        services.AddSingleton(httpClient);
        services.AddGitcgSkia();

        await using var provider = services.BuildServiceProvider();

        var scenarios = BuildOfflineScenarios()
            .Where(s => options.IncludesCreator(s.CreatorKey))
            .ToArray();

        if (scenarios.Length == 0)
        {
            await stderr.WriteLineAsync("No preview scenarios matched the requested --creator filter.");
            return 1;
        }

        var items = await RenderScenariosAsync(provider, scenarios, options.OutputDirectory, stdout, cancellationToken);
        await WriteGalleryAsync(items, "Offline Fixtures", options, stdout, cancellationToken);
        return 0;
    }

    private static async Task<int> RunLiveDeckPreviewAsync(
        PreviewCliOptions options,
        TextWriter stdout,
        TextWriter stderr,
        CancellationToken cancellationToken
    )
    {
        if (!HasAnyDeckCreator(options))
        {
            await stderr.WriteLineAsync(
                "--live mode only supports deck creators (deck-simplest, deck-gamebg, deck-genshincards).");
            return 1;
        }

        using var diskCacheHandler = new DiskCachingHttpMessageHandler(options.CacheDirectory);
        using var imageHttpClient = new HttpClient(diskCacheHandler);
        await using var provider = BuildLiveServiceProvider(imageHttpClient);

        var deckData = await DecodeLiveDeckAsync(
            provider.GetRequiredService<HoyolabHttpClientService>(),
            options.LiveSharingCode!,
            options.Language,
            stderr);

        if (deckData is null)
        {
            return 1;
        }

        var filtered = BuildLiveScenarios(deckData, options.Language)
            .Where(s => options.IncludesCreator(s.CreatorKey))
            .ToArray();

        var items = await RenderScenariosAsync(provider, filtered, options.OutputDirectory, stdout, cancellationToken);
        await WriteGalleryAsync(items, $"Live Sharing Code ({options.Language})", options, stdout, cancellationToken);
        return 0;
    }

    private static bool HasAnyDeckCreator(PreviewCliOptions options)
        => options.IncludesCreator("deck-simplest") ||
           options.IncludesCreator("deck-gamebg") ||
           options.IncludesCreator("deck-genshincards");

    private static ServiceProvider BuildLiveServiceProvider(HttpClient imageHttpClient)
    {
        var services = new ServiceCollection();
        services.AddHybridCache();
        services.AddSingleton(imageHttpClient);
        services.AddSingleton(Options.Create(new HoyolabHttpClientOptions()));
        services.AddHttpClient("HoyolabHttpClient")
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false });
        services.AddHttpClient<HoyolabHttpClientService>()
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false });
        services.AddGitcgSkia();
        return services.BuildServiceProvider();
    }

    private static async Task<IDeckData?> DecodeLiveDeckAsync(
        HoyolabHttpClientService hoyolab,
        string sharingCode,
        string language,
        TextWriter stderr
    )
    {
        try
        {
            var decodeResult = await hoyolab.DecodeCardCodeAsync(code: sharingCode, lang: language);
            if (decodeResult.Validate.Failed || decodeResult.Data is null)
            {
                var message = decodeResult.Validate.FailureMessage ?? "Unknown HoYoLAB decode validation error.";
                await stderr.WriteLineAsync($"Failed to decode sharing code: {message}");
                return null;
            }

            if (decodeResult.Data.RoleCards.Count == 0 && decodeResult.Data.ActionCards.Count == 0)
            {
                await stderr.WriteLineAsync("Decoded deck returned 0 role and action cards.");
                return null;
            }

            return decodeResult.Data;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            await stderr.WriteLineAsync($"Failed to fetch sharing code from HoYoLAB: {ex.Message}");
            return null;
        }
    }

    private static IReadOnlyList<PreviewScenario> BuildLiveScenarios(IDeckData deckData, string language)
        =>
        [
            new(
                "live-deck-simplest.png",
                "deck-simplest",
                "Live Simplest Deck",
                $"Decoded sharing code ({language}) rendered with SimplestDeckImageCreator.",
                sp => sp.GetRequiredService<SimplestDeckImageCreator>()
                    .CreateImageAsync(deckData, new SimplestDeckImageOptions())),
            new(
                "live-deck-gamebg.png",
                "deck-gamebg",
                "Live Game Background Deck",
                $"Decoded sharing code ({language}) rendered with GameBackgroundDeckImageCreator.",
                async sp =>
                {
                    var creator = sp.GetRequiredService<GameBackgroundDeckImageCreator>();
                    creator.Options = new GameBackgroundDeckImageOptions { Author = "Live Preview" };
                    return await creator.CreateImageAsync(deckData);
                }),
            new(
                "live-deck-genshincards.png",
                "deck-genshincards",
                "Live Genshincards Deck",
                $"Decoded sharing code ({language}) rendered with GenshincardsDeckImageCreator.",
                sp => sp.GetRequiredService<GenshincardsDeckImageCreator>()
                    .CreateImageAsync(deckData))
        ];

    public static IReadOnlyList<PreviewScenario> BuildOfflineScenarios()
    {
        var standardDeck = DeckRenderFixtures.CreateStandardDeck();
        var alternateDeck = DeckRenderFixtures.CreateAlternateDeck();
        var standardStats = CardStatsRenderFixtures.CreateStandardStats();
        var edgeStats = CardStatsRenderFixtures.CreateEdgeCaseStats();
        var victoryMatch = MatchTrackingRenderFixtures.CreateVictoryMatchCard();
        var defeatEdgeMatch = MatchTrackingRenderFixtures.CreateDefeatEdgeMatchCard();
        var cjkMatch = MatchTrackingRenderFixtures.CreateCjkMatchCard();
        var standardMatchOverview = MatchTrackingRenderFixtures.CreateStandardOverview();
        var edgeMatchOverview = MatchTrackingRenderFixtures.CreateEdgeOverview();

        return
        [
            new(
                "deck-simplest-standard.png",
                "deck-simplest",
                "Simplest Deck (Default 10 Columns)",
                "3 role cards + 30 action cards with Arcane Legend border on transparent canvas.",
                sp => sp.GetRequiredService<SimplestDeckImageCreator>()
                    .CreateImageAsync(standardDeck, new SimplestDeckImageOptions())),
            new(
                "deck-simplest-custom.png",
                "deck-simplest",
                "Simplest Deck (6 Columns, #1E2433)",
                "Custom background color and 6-column action card grid.",
                sp => sp.GetRequiredService<SimplestDeckImageCreator>()
                    .CreateImageAsync(standardDeck, new SimplestDeckImageOptions
                    {
                        ActionCardColumns = 6,
                        BackgroundColor = "#1E2433"
                    })),
            new(
                "deck-gamebg-standard.png",
                "deck-gamebg",
                "Game Background Deck",
                "In-game background layout with author label and Arcane Legend border.",
                async sp =>
                {
                    var creator = sp.GetRequiredService<GameBackgroundDeckImageCreator>();
                    creator.Options = new GameBackgroundDeckImageOptions { Author = "Preview Author" };
                    return await creator.CreateImageAsync(standardDeck);
                }),
            new(
                "deck-genshincards-single.png",
                "deck-genshincards",
                "Genshincards Single Deck",
                "Single deck with Arcane Legend purple gradient, dual-skill cost alignment, and wrapped card names.",
                sp => sp.GetRequiredService<GenshincardsDeckImageCreator>()
                    .CreateImageAsync(standardDeck)),
            new(
                "deck-genshincards-multi.png",
                "deck-genshincards",
                "Genshincards Side-by-Side (2 Decks)",
                "Two decks rendered side-by-side to verify multi-deck spacing and cropping.",
                sp => sp.GetRequiredService<GenshincardsDeckImageCreator>()
                    .CreateImageAsync(standardDeck, alternateDeck)),
            new(
                "stats-dashboard-standard.png",
                "stats-dashboard",
                "CardStats Dashboard (Standard)",
                "Summary donut gauge, ranked character win rates, character usage, and portrait action card art.",
                sp => sp.GetRequiredService<DashboardCardStatsImageCreator>()
                    .CreateImageAsync(standardStats)),
            new(
                "stats-dashboard-edge.png",
                "stats-dashboard",
                "CardStats Dashboard (Edge Cases)",
                "Empty win-rate panels notice, long name truncation, and broken/corrupt/empty icon fallbacks.",
                sp => sp.GetRequiredService<DashboardCardStatsImageCreator>()
                    .CreateImageAsync(edgeStats)),
            new(
                "stats-charts-standard.png",
                "stats-charts",
                "CardStats Charts (Standard)",
                "Meta Matrix quadrant scatter plot and 5-point snapshot win-rate trend chart.",
                sp => sp.GetRequiredService<ChartsCardStatsImageCreator>()
                    .CreateImageAsync(standardStats)),
            new(
                "stats-charts-edge.png",
                "stats-charts",
                "CardStats Charts (Edge Cases)",
                "Overlapping scatter points collision resolution, failing icons, and < 2 snapshot points fallback.",
                sp => sp.GetRequiredService<ChartsCardStatsImageCreator>()
                    .CreateImageAsync(edgeStats)),
            new(
                "match-card-victory.png",
                "match-card",
                "Match Card (Victory)",
                "Victory match notification card with 3v3 character avatars, names, and stats included pill.",
                sp => sp.GetRequiredService<MatchCardImageCreator>()
                    .CreateImageAsync(victoryMatch)),
            new(
                "match-card-defeat-edge.png",
                "match-card",
                "Match Card (Defeat & Edge Cases)",
                "Defeat card with excluded stats badge, missing/corrupt icons, partial lineup, and long name truncation.",
                sp => sp.GetRequiredService<MatchCardImageCreator>()
                    .CreateImageAsync(defeatEdgeMatch)),
            new(
                "match-card-cjk.png",
                "match-card",
                "Match Card (CJK / Japanese)",
                "Japanese and mixed Latin+CJK player names, mode titles, and placeholder initials.",
                sp => sp.GetRequiredService<MatchCardImageCreator>()
                    .CreateImageAsync(cjkMatch)),
            new(
                "match-stats-overview.png",
                "match-stats",
                "Match Stats Overview (Standard)",
                "KPI cards, win-rate donut, recent form blocks, mode breakdown bars, and top lineups.",
                sp => sp.GetRequiredService<MatchStatsOverviewImageCreator>()
                    .CreateImageAsync(standardMatchOverview)),
            new(
                "match-stats-overview-edge.png",
                "match-stats",
                "Match Stats Overview (Edge Cases)",
                "Short recent form, empty mode breakdown, long scope truncation, and failing lineup icons.",
                sp => sp.GetRequiredService<MatchStatsOverviewImageCreator>()
                    .CreateImageAsync(edgeMatchOverview))
        ];
    }

    private static async Task<List<PreviewGalleryItem>> RenderScenariosAsync(
        IServiceProvider provider,
        IReadOnlyList<PreviewScenario> scenarios,
        string outputDirectory,
        TextWriter stdout,
        CancellationToken cancellationToken
    )
    {
        List<PreviewGalleryItem> items = [];

        foreach (var scenario in scenarios)
        {
            await using var stream = await scenario.RenderAsync(provider);
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory, cancellationToken);
            var bytes = memory.ToArray();

            var outputPath = Path.Combine(outputDirectory, scenario.FileName);
            await File.WriteAllBytesAsync(outputPath, bytes, cancellationToken);

            using var decoded = SKBitmap.Decode(bytes) ??
                throw new InvalidOperationException($"Rendered image for '{scenario.FileName}' could not be decoded as PNG.");

            items.Add(new PreviewGalleryItem(
                FileName: scenario.FileName,
                CreatorKey: scenario.CreatorKey,
                ScenarioName: scenario.ScenarioName,
                Description: scenario.Description,
                Width: decoded.Width,
                Height: decoded.Height,
                SizeBytes: bytes.LongLength));

            await stdout.WriteLineAsync($"Rendered {scenario.FileName} ({decoded.Width}x{decoded.Height})");
        }

        return items;
    }

    private static async Task WriteGalleryAsync(
        IReadOnlyList<PreviewGalleryItem> items,
        string modeLabel,
        PreviewCliOptions options,
        TextWriter stdout,
        CancellationToken cancellationToken
    )
    {
        var html = PreviewGalleryGenerator.BuildHtml(items, modeLabel, DateTimeOffset.UtcNow);
        var indexPath = Path.Combine(options.OutputDirectory, "index.html");
        await File.WriteAllTextAsync(indexPath, html, cancellationToken);

        await stdout.WriteLineAsync($"Gallery written to: {indexPath}");

        if (options.OpenBrowser)
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = indexPath,
                UseShellExecute = true
            });
        }
    }
}
