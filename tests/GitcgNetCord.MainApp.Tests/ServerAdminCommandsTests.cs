using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.Core.Enums;
using GitcgNetCord.MainApp.Enums;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Infrastructure;
using GitcgNetCord.MainApp.Commands.Slash;
using GitcgNetCord.MainApp.Modules;
using GitcgNetCord.MainApp.Modules.Feats;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NetCord;
using NetCord.Hosting.Services.ApplicationCommands;
using NetCord.Hosting.Services.ComponentInteractions;
using NetCord.JsonModels;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;
using NetCord.Services.ComponentInteractions;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class ServerAdminCommandsTests
{
    private static AppDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: $"TestDb_{Guid.NewGuid()}")
            .Options;

        return new AppDbContext(options);
    }

    [Fact]
    public void AddDiscordBotModules_RegistersServerAndFeatureModulesWithoutErrors()
    {
        var builder = Host.CreateDefaultBuilder();
        builder.ConfigureServices(services =>
        {
            services.AddApplicationCommands();
            services.AddComponentInteractions<ButtonInteraction, ButtonInteractionContext>();
            services.AddComponentInteractions<StringMenuInteraction, StringMenuInteractionContext>();
        });

        var host = builder.Build();

        // Verifies ServerModule, CardCodeModule, and CardSnapshotModule all register their slash command groups cleanly
        host.AddServerModule();
        host.AddCardCodeModule();
        host.AddCardSnapshotModule();

        var commandService = host.Services.GetService<IApplicationCommandService>();
        Assert.NotNull(commandService);
    }

    [Fact]
    public async Task ServerOverview_WithConfiguredSettings_RetrievesAllGuildMetadataCorrectly()
    {
        using var dbContext = CreateInMemoryDbContext();
        var configService = new DiscordGuildConfigService(dbContext);
        var cardCodeService = new DiscordCardCodeChannelService(dbContext);
        var reportService = new DiscordDailyReportService(dbContext);

        const ulong guildId = 123456789012345678;
        const string inviteUrl = "https://discord.gg/gcg-test";
        const ulong cardCodeChannelId1 = 111111;
        const ulong cardCodeChannelId2 = 222222;
        const ulong reportChannelId = 333333;

        // Configure invite
        await configService.SetInviteUrlAsync(guildId, inviteUrl);

        // Configure card code channels
        await cardCodeService.AddAsync(cardCodeChannelId1, guildId, SharingDecodeType.ImageGameBackground);
        await cardCodeService.AddAsync(cardCodeChannelId2, guildId, SharingDecodeType.Text);

        // Configure daily report parent channel
        await reportService.AddReportChannelAsync(reportChannelId, guildId);

        // Fetch overview data
        var config = await configService.GetConfigAsync(guildId);
        var cardCodeChannels = await cardCodeService.GetByGuildAsync(guildId);
        var reportChannels = await reportService.GetReportChannelsByGuildAsync(guildId);

        Assert.NotNull(config);
        Assert.Equal(inviteUrl, config.InviteUrl);

        Assert.Equal(2, cardCodeChannels.Count);
        Assert.Contains(cardCodeChannels, c => c.Id == cardCodeChannelId1 && c.SharingDecodeType == SharingDecodeType.ImageGameBackground);
        Assert.Contains(cardCodeChannels, c => c.Id == cardCodeChannelId2 && c.SharingDecodeType == SharingDecodeType.Text);

        Assert.Single(reportChannels);
        Assert.Equal(reportChannelId, reportChannels[0].Id);
        Assert.Equal(guildId, reportChannels[0].GuildId);
    }

    [Fact]
    public async Task ServerOverview_WithEmptyConfiguration_ReturnsNullConfigAndEmptyCollections()
    {
        using var dbContext = CreateInMemoryDbContext();
        var configService = new DiscordGuildConfigService(dbContext);
        var cardCodeService = new DiscordCardCodeChannelService(dbContext);
        var reportService = new DiscordDailyReportService(dbContext);

        const ulong guildId = 999999999999999999;

        var config = await configService.GetConfigAsync(guildId);
        var cardCodeChannels = await cardCodeService.GetByGuildAsync(guildId);
        var reportChannels = await reportService.GetReportChannelsByGuildAsync(guildId);

        Assert.Null(config);
        Assert.Empty(cardCodeChannels);
        Assert.Empty(reportChannels);
    }

    [Fact]
    public async Task CardCodeChannelService_AddUpdateRemove_OperatesCorrectly()
    {
        using var dbContext = CreateInMemoryDbContext();
        var cardCodeService = new DiscordCardCodeChannelService(dbContext);

        const ulong channelId = 444555;
        const ulong guildId = 888999;

        // Add channel
        var (addedChannel, isNew) = await cardCodeService.AddAsync(channelId, guildId, SharingDecodeType.ImageGameBackground);
        Assert.True(isNew);
        Assert.Equal(SharingDecodeType.ImageGameBackground, addedChannel.SharingDecodeType);

        // Update channel style
        var (updatedChannel, isNewSecond) = await cardCodeService.AddAsync(channelId, guildId, SharingDecodeType.ImageSimplest);
        Assert.False(isNewSecond);
        Assert.Equal(SharingDecodeType.ImageSimplest, updatedChannel.SharingDecodeType);

        // Remove channel
        var removed = await cardCodeService.RemoveAsync(channelId);
        Assert.True(removed);

        // Verify gone
        var channels = await cardCodeService.GetByGuildAsync(guildId);
        Assert.Empty(channels);
    }

    [Fact]
    public async Task DailyReportChannelService_AddAndRemove_OperatesCorrectly()
    {
        using var dbContext = CreateInMemoryDbContext();
        var reportService = new DiscordDailyReportService(dbContext);

        const ulong channelId = 777888;
        const ulong guildId = 555666;

        // Add
        var (channel, isNew) = await reportService.AddReportChannelAsync(channelId, guildId);
        Assert.True(isNew);
        Assert.Equal(channelId, channel.Id);

        // List
        var list = await reportService.GetReportChannelsByGuildAsync(guildId);
        Assert.Single(list);

        // Remove
        var removed = await reportService.RemoveReportChannelAsync(channelId);
        Assert.True(removed);

        // Verify gone
        var emptyList = await reportService.GetReportChannelsByGuildAsync(guildId);
        Assert.Empty(emptyList);
    }

    [Fact]
    public void ResolveDirectMatchChannelTarget_AllowsTextAndAnnouncementChannelsAndRejectsThreadsForumsDmsAndOtherGuilds()
    {
        var restClient = new RestClient();
        const ulong guildId = 777001;
        const ulong otherGuildId = 777002;

        var textChannel = new TextGuildChannel(new JsonChannel { Id = 1001, Type = ChannelType.TextGuildChannel }, guildId, restClient);
        var announcementChannel = new AnnouncementGuildChannel(new JsonChannel { Id = 1002, Type = ChannelType.AnnouncementGuildChannel }, guildId, restClient);
        var threadChannel = new PublicGuildThread(new JsonChannel { Id = 1003, GuildId = guildId, ParentId = 1001, Type = ChannelType.PublicGuildThread }, restClient);
        var forumChannel = new ForumGuildChannel(new JsonChannel { Id = 1004, Type = ChannelType.ForumGuildChannel }, guildId, restClient);
        var dmChannel = new DMChannel(new JsonChannel { Id = 1005, Type = ChannelType.DMChannel }, restClient);
        var foreignTextChannel = new TextGuildChannel(new JsonChannel { Id = 1006, Type = ChannelType.TextGuildChannel }, otherGuildId, restClient);

        var (okTextId, okTextErr) = ServerSlashCommand.ResolveDirectMatchChannelTarget(textChannel, guildId);
        Assert.Equal(1001UL, okTextId);
        Assert.Null(okTextErr);

        var (okAnnId, okAnnErr) = ServerSlashCommand.ResolveDirectMatchChannelTarget(announcementChannel, guildId);
        Assert.Equal(1002UL, okAnnId);
        Assert.Null(okAnnErr);

        var (_, threadErr) = ServerSlashCommand.ResolveDirectMatchChannelTarget(threadChannel, guildId);
        Assert.NotNull(threadErr);

        var (_, forumErr) = ServerSlashCommand.ResolveDirectMatchChannelTarget(forumChannel, guildId);
        Assert.NotNull(forumErr);

        var (_, dmErr) = ServerSlashCommand.ResolveDirectMatchChannelTarget(dmChannel, guildId);
        Assert.NotNull(dmErr);

        var (_, foreignErr) = ServerSlashCommand.ResolveDirectMatchChannelTarget(foreignTextChannel, guildId);
        Assert.NotNull(foreignErr);
    }

    [Fact]
    public void BuildOverviewEmbed_IncludesMatchTrackingChannelsAndQuickHint()
    {
        var populatedEmbed = ServerSlashCommand.BuildOverviewEmbed(
            new DiscordGuildConfig { GuildId = 1, InviteUrl = "https://discord.gg/test" },
            [new DiscordCardCodeChannel { Id = 11, GuildId = 1 }],
            [new DiscordDailyReportChannel { Id = 22, GuildId = 1 }],
            [new DiscordMatchTrackingChannel { Id = 33, GuildId = 1 }]
        );

        var matchField = populatedEmbed.Fields!.First(f => f.Name?.Contains("Match Tracking Channels (1)") == true);
        Assert.Contains("<#33>", matchField.Value);
        var quickField = populatedEmbed.Fields!.First(f => f.Name?.Contains("Quick Admin Commands") == true);
        Assert.Contains("/server match-channel add [channel]", quickField.Value);

        var emptyEmbed = ServerSlashCommand.BuildOverviewEmbed(null, [], [], []);
        var emptyMatchField = emptyEmbed.Fields!.First(f => f.Name?.Contains("Match Tracking Channels (0)") == true);
        Assert.Contains("None registered", emptyMatchField.Value);

        var listEmbed = ServerSlashCommand.BuildMatchChannelsListEmbed([
            new DiscordMatchTrackingChannel { Id = 33, GuildId = 1 }
        ]);
        Assert.Equal("Approved Direct Match-Tracking Channels", listEmbed.Title);
        Assert.Contains("<#33>", listEmbed.Description);
    }
}
