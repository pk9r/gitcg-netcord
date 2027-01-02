using System.Text.Json;
using System.Text.RegularExpressions;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.Core.Localization;
using GitcgNetCord.Core.Models;
using GitcgNetCord.MainApp.Commands.Interactions;
using GitcgNetCord.MainApp.Commands.Slash;
using GitcgNetCord.MainApp.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using NetCord.Rest;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class BotLocalizationTests
{
    private static AppDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"BotLocaleDb_{Guid.NewGuid()}")
            .Options;
        return new AppDbContext(options);
    }

    private static HybridCache CreateHybridCache()
    {
        var services = new ServiceCollection();
        services.AddHybridCache();
        return services.BuildServiceProvider().GetRequiredService<HybridCache>();
    }

    [Fact]
    public void Catalogs_HaveExactKeyAndPlaceholderParity()
    {
        var localizer = new JsonBotLocalizer();
        var en = localizer.GetCatalog(BotLocale.EnUs);
        var vi = localizer.GetCatalog(BotLocale.ViVn);

        Assert.NotEmpty(en);
        Assert.Equal(en.Keys.OrderBy(k => k), vi.Keys.OrderBy(k => k));

        foreach (var (key, enTemplate) in en)
        {
            var viTemplate = vi[key];
            var enPlaceholders = JsonBotLocalizer.ExtractPlaceholders(enTemplate);
            var viPlaceholders = JsonBotLocalizer.ExtractPlaceholders(viTemplate);
            Assert.True(
                enPlaceholders.SetEquals(viPlaceholders),
                $"Placeholder mismatch for key '{key}': en=[{string.Join(", ", enPlaceholders)}], vi=[{string.Join(", ", viPlaceholders)}]"
            );
        }
    }

    [Fact]
    public void Catalogs_ButtonLabelsAndDescriptions_RespectDiscordLimits()
    {
        var localizer = new JsonBotLocalizer();
        foreach (var locale in BotLocale.SupportedLocales)
        {
            foreach (var (key, value) in localizer.GetCatalog(locale))
            {
                if (key.Contains(".btn_", StringComparison.Ordinal))
                {
                    Assert.True(value.Length <= 80, $"Button label '{key}' ({locale}) exceeds 80 chars: {value.Length}");
                }

                if (key.EndsWith("_desc", StringComparison.Ordinal) || key.EndsWith(".placeholder", StringComparison.Ordinal))
                {
                    Assert.True(value.Length <= 100, $"Option/placeholder '{key}' ({locale}) exceeds 100 chars: {value.Length}");
                }
            }
        }
    }

    [Fact]
    public void JsonBotLocalizer_MissingKeyInVi_FallsBackToEnThenKey()
    {
        var localizer = new JsonBotLocalizer(new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            [BotLocale.EnUs] = new Dictionary<string, string>
            {
                ["hello"] = "Hello {name}",
                ["only_en"] = "English only"
            },
            [BotLocale.ViVn] = new Dictionary<string, string>
            {
                ["hello"] = "Xin chào {name}"
            }
        });

        Assert.Equal("Xin chào Alice", localizer.Format(BotLocale.ViVn, "hello", ("name", "Alice")));
        Assert.Equal("English only", localizer.Get(BotLocale.ViVn, "only_en"));
        Assert.Equal("missing.key", localizer.Get(BotLocale.ViVn, "missing.key"));
    }

    [Fact]
    public void ViCommandMetadata_UsesHybridAsciiAndExcludesOperatorCommand()
    {
        var metadataPath = Path.Combine(AppContext.BaseDirectory, "Localization", "vi.json");
        Assert.True(File.Exists(metadataPath), $"Expected command metadata at '{metadataPath}'.");

        using var doc = JsonDocument.Parse(File.ReadAllText(metadataPath));
        var commands = doc.RootElement.GetProperty("commands");

        Assert.False(commands.TryGetProperty("update-emojis", out _), "Operator-only command update-emojis must stay English-only.");

        string[] retainedNouns = ["card", "deck", "tcg", "server", "dashboard", "hoyolab"];
        foreach (var noun in retainedNouns)
        {
            Assert.Equal(noun, commands.GetProperty(noun).GetProperty("name").GetString());
        }

        var asciiNameRegex = new Regex("^[a-z0-9_-]{1,32}$", RegexOptions.CultureInvariant);

        void ValidateCommandNode(string key, JsonElement node, bool isContextMenu)
        {
            if (node.TryGetProperty("name", out var nameProp))
            {
                var name = nameProp.GetString()!;
                if (!isContextMenu)
                {
                    Assert.True(asciiNameRegex.IsMatch(name), $"Vietnamese command/option name '{name}' (key '{key}') must be lowercase ASCII without diacritics.");
                }
            }

            if (node.TryGetProperty("description", out var descProp))
            {
                var desc = descProp.GetString()!;
                Assert.InRange(desc.Length, 1, 100);
            }

            if (node.TryGetProperty("parameters", out var parameters))
            {
                foreach (var param in parameters.EnumerateObject())
                {
                    ValidateCommandNode($"{key}.param.{param.Name}", param.Value, isContextMenu: false);
                }
            }

            if (node.TryGetProperty("subcommands", out var subcommands))
            {
                foreach (var sub in subcommands.EnumerateObject())
                {
                    ValidateCommandNode($"{key}.{sub.Name}", sub.Value, isContextMenu: false);
                }
            }
        }

        foreach (var cmd in commands.EnumerateObject())
        {
            ValidateCommandNode(cmd.Name, cmd.Value, isContextMenu: cmd.Name == "Scan Deck Image");
        }
    }

    [Theory]
    [InlineData("vi", "vi-VN")]
    [InlineData("vi-VN", "vi-VN")]
    [InlineData("en-US", "en-US")]
    [InlineData("ja", "en-US")]
    [InlineData(null, "en-US")]
    public void BotLocale_Normalize_MapsExpectedLocale(string? input, string expected)
    {
        Assert.Equal(expected, BotLocale.Normalize(input));
    }

    [Fact]
    public void BotLocale_ToHoyolabLanguage_MapsCorrectly()
    {
        Assert.Equal("vi-vn", BotLocale.ToHoyolabLanguage(BotLocale.ViVn));
        Assert.Equal("en-us", BotLocale.ToHoyolabLanguage(BotLocale.EnUs));
        Assert.Equal("en-us", BotLocale.ToHoyolabLanguage("ja"));
    }

    [Fact]
    public async Task BotLocaleResolver_PrecedenceAndCacheInvalidation_WorkAsSpecified()
    {
        await using var db = CreateInMemoryDbContext();
        var cache = CreateHybridCache();

        db.DiscordUsers.Add(new DiscordUser { Id = 1UL, PreferredLocale = BotLocale.ViVn });
        db.DiscordUsers.Add(new DiscordUser { Id = 2UL, PreferredLocale = null });
        db.DiscordGuildConfigs.Add(new DiscordGuildConfig { GuildId = 10UL, DefaultLocale = BotLocale.EnUs });
        db.DiscordGuildConfigs.Add(new DiscordGuildConfig { GuildId = 20UL, DefaultLocale = BotLocale.ViVn });
        await db.SaveChangesAsync();

        var resolver = new BotLocaleResolver(db, cache);

        // User overrides guild & interaction locale
        Assert.Equal(BotLocale.ViVn, await resolver.ResolveInteractionAsync(1UL, 10UL, "en-US"));
        // Guild overrides interaction locale when user is Auto
        Assert.Equal(BotLocale.ViVn, await resolver.ResolveInteractionAsync(2UL, 20UL, "en-US"));
        // Interaction locale applies when both are Auto
        Assert.Equal(BotLocale.ViVn, await resolver.ResolveInteractionAsync(999UL, 999UL, "vi"));
        // Unsupported interaction locale falls back to en-US
        Assert.Equal(BotLocale.EnUs, await resolver.ResolveInteractionAsync(999UL, 999UL, "ja"));

        // Gateway handler precedence
        Assert.Equal(BotLocale.ViVn, await resolver.ResolveGatewayAsync(1UL, 10UL));
        Assert.Equal(BotLocale.ViVn, await resolver.ResolveGatewayAsync(2UL, 20UL));
        Assert.Equal(BotLocale.EnUs, await resolver.ResolveGatewayAsync(999UL, null));

        // Background delivery precedence
        Assert.Equal(BotLocale.ViVn, await resolver.ResolveDeliveryAsync(1UL, 0UL, isSharedChannel: false));
        Assert.Equal(BotLocale.ViVn, await resolver.ResolveDeliveryAsync(1UL, 10UL, isSharedChannel: false));
        Assert.Equal(BotLocale.EnUs, await resolver.ResolveDeliveryAsync(1UL, 10UL, isSharedChannel: true));

        // Cache invalidation reflects DB change immediately
        var guild = await db.DiscordGuildConfigs.FindAsync(10UL);
        guild!.DefaultLocale = BotLocale.ViVn;
        await db.SaveChangesAsync();
        await resolver.InvalidateGuildAsync(10UL);

        Assert.Equal(BotLocale.ViVn, await resolver.ResolveDeliveryAsync(1UL, 10UL, isSharedChannel: true));
    }

    [Fact]
    public async Task Dashboard_SelectLanguageCoreAsync_PersistsResetsAndRejectsMismatch()
    {
        await using var db = CreateInMemoryDbContext();
        var cache = CreateHybridCache();
        var userService = new DiscordUserService(db);
        var resolver = new BotLocaleResolver(db, cache);
        var localizer = new JsonBotLocalizer();

        // Unauthorized mismatched user cannot update another user's locale
        var denied = await DashboardComponentInteraction.SelectLanguageCoreAsync(
            userService, resolver, localizer,
            ownerUserId: 100UL, interactingUserId: 200UL,
            selectedValue: BotLocale.ViVn, guildId: null, interactionLocale: "en-US"
        );
        Assert.False(denied.Success);
        Assert.Null(await db.DiscordUsers.FindAsync(100UL));

        // Invalid locale rejected
        var invalid = await DashboardComponentInteraction.SelectLanguageCoreAsync(
            userService, resolver, localizer,
            ownerUserId: 100UL, interactingUserId: 100UL,
            selectedValue: "fr-FR", guildId: null, interactionLocale: "en-US"
        );
        Assert.False(invalid.Success);

        // Unlinked/DM user creates DiscordUser row and switches to vi-VN
        var setVi = await DashboardComponentInteraction.SelectLanguageCoreAsync(
            userService, resolver, localizer,
            ownerUserId: 100UL, interactingUserId: 100UL,
            selectedValue: BotLocale.ViVn, guildId: null, interactionLocale: "en-US"
        );
        Assert.True(setVi.Success);
        Assert.Equal(BotLocale.ViVn, setVi.ResolvedLocale);
        Assert.Equal(BotLocale.ViVn, (await db.DiscordUsers.FindAsync(100UL))!.PreferredLocale);

        // Reset to Auto sets PreferredLocale to null and falls back
        var resetAuto = await DashboardComponentInteraction.SelectLanguageCoreAsync(
            userService, resolver, localizer,
            ownerUserId: 100UL, interactingUserId: 100UL,
            selectedValue: BotLocale.Auto, guildId: null, interactionLocale: "en-US"
        );
        Assert.True(resetAuto.Success);
        Assert.Equal(BotLocale.EnUs, resetAuto.ResolvedLocale);
        Assert.Null((await db.DiscordUsers.FindAsync(100UL))!.PreferredLocale);
    }

    [Fact]
    public void DashboardAndServerBuilders_RenderVietnameseAndIncludeLanguageControls()
    {
        var localizer = new JsonBotLocalizer();
        var state = new UserDashboardState(
            DiscordUserId: 42UL,
            GuildId: null,
            ChannelId: 1UL,
            Accounts: [],
            ActiveAccount: null,
            DailySnapshotCount: 0,
            CustomSnapshotCount: 0,
            VersionSnapshotCount: 0,
            RecentSnapshots: [],
            ReportDestinations: [],
            MatchDestinations: [],
            TotalTrackedMatches: 0,
            IncludedTrackedMatches: 0,
            LastMatch: null,
            ApprovedReportChannels: [],
            ApprovedMatchChannels: [],
            SuggestedCommunityGuilds: [],
            PreferredLocale: BotLocale.ViVn
        );

        var components = UserDashboardComponentBuilder.BuildDashboardComponents(
            state, UserDashboardView.Overview, localizer: localizer, locale: BotLocale.ViVn
        );
        var container = Assert.IsType<ComponentContainerProperties>(components[0]);
        var menus = container.OfType<StringMenuProperties>().ToList();
        Assert.Contains(menus, m => m.CustomId == DashboardCustomIds.LanguageMenu(42UL, UserDashboardView.Overview));

        var overview = ServerSlashCommand.BuildOverviewEmbed(
            new DiscordGuildConfig { GuildId = 1UL, DefaultLocale = BotLocale.ViVn },
            [], [], [], localizer, BotLocale.ViVn
        );
        Assert.Equal("Tổng quan cấu hình server", overview.Title);
        Assert.Contains(overview.Fields!, f => f.Name == "🌐 Ngôn ngữ mặc định của bot" && f.Value != null && f.Value.Contains("Tiếng Việt"));
    }

    [Fact]
    public void DeliveryBuilders_TranslateFixedLabelsWhilePreservingDynamicDataAndInvariantPercent()
    {
        var localizer = new JsonBotLocalizer();
        var match = new TrackedMatch
        {
            Id = Guid.NewGuid(),
            GameUid = "800123456",
            Region = "os_asia",
            MatchType = "Matching Mode",
            IsWin = true,
            SelfName = "Traveler",
            OppositeName = "Paimon",
            MatchTimeUtc = new DateTimeOffset(2027, 1, 2, 12, 0, 0, TimeSpan.Zero),
            IsWhitelistedMode = true,
            IsStatsIncluded = true
        };

        var embed = MatchNotificationDeliveryService.BuildMatchNotificationEmbed(
            match, "800123456", "os_asia", localizer: localizer, locale: BotLocale.ViVn
        );
        Assert.Equal("Trận mới: Chế độ ghép trận", embed.Title);
        Assert.Contains(embed.Fields!, f => f.Name == "Cặp đấu" && f.Value != null && f.Value.Contains("Traveler") && f.Value.Contains("Paimon"));
        Assert.Contains(embed.Fields!, f => f.Name == "Kết quả" && f.Value == "Chiến thắng");

        // Culture-invariant percentage check
        Assert.Equal("62.5%", DailyReportDeliveryService.FormatWinRate(0.625f));
    }
}
