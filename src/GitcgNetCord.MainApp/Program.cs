using GitcgNetCord.Core.Configuration;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp;
using GitcgNetCord.MainApp.Components;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.MainApp.Extensions;
using System.Text;
using GitcgEngine.Cards;
using GitcgEngine.Serialization;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.MainApp.Infrastructure.MatchRecorder;
using GitcgNetCord.MainApp.Infrastructure.MatchRecorder.Persistence;
using GitcgNetCord.MainApp.Infrastructure;
using HoyolabHttpClient.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.FluentUI.AspNetCore.Components;
using NetCord.Hosting.Services.ApplicationCommands;

return await MainAppHost.RunAsync(args);

namespace GitcgNetCord.MainApp
{
    public static class MainAppHost
    {
        public static async Task<int> RunAsync(string[] args)
        {
            if (args.Any(a => a.Equals("--seed", StringComparison.OrdinalIgnoreCase)))
            {
                return await RunSeedAsync(args);
            }

            var app = Build(args);
            await app.RunAsync();
            return 0;
        }

        public static WebApplication Build(
            string[] args,
            Action<WebApplicationBuilder>? configureBuilder = null,
            bool useExternalBackingServices = true
        )
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.AddServiceDefaults();

            if (useExternalBackingServices)
            {
                builder.Configuration.AddOpenBaoConfiguration();
            }
            else
            {
                // Isolate in-memory test hosts from developer workstation user-secrets.
                ((IConfigurationBuilder)builder.Configuration).RemoveUserSecretsSources();
            }

            configureBuilder?.Invoke(builder);

            builder.Configuration.ValidateDiscordConfiguration(builder.Environment);
            var isHeadless = builder.Configuration.ShouldRunHeadless(builder.Environment);

            if (useExternalBackingServices)
            {
                builder.AddRedisDistributedCache("redis");
                builder.AddNpgsqlDbContext<AppDbContext>("gitcgnetcorddb", configureDbContextOptions: options =>
                {
                    options.UseNpgsql(npgsql => npgsql.MigrationsAssembly("GitcgNetCord.MainApp"));
                });

                var matchRecorderEnabled = builder.Configuration
                    .GetValue<bool>($"{MatchRecorderOptions.ConfigurationSectionName}:Enabled");
                if (matchRecorderEnabled)
                {
                    builder.AddNpgsqlDbContext<MatchRecorderDbContext>("gitcgnetcorddb", configureDbContextOptions: options =>
                    {
                        options.UseNpgsql(npgsql =>
                        {
                            npgsql.MigrationsAssembly("GitcgNetCord.MainApp");
                            npgsql.MigrationsHistoryTable(
                                MatchRecorderDbContext.MigrationsHistoryTableName,
                                MatchRecorderDbContext.SchemaName
                            );
                        });
                    });
                }
            }
            else
            {
                builder.Services.AddDistributedMemoryCache();
            }

            builder.Services.AddHybridCache(options =>
            {
                // The 642+ card deck scanner fingerprint index exceeds HybridCache's default 1 MiB payload limit.
                options.MaximumPayloadBytes = 8 * 1024 * 1024;
            });
            builder.AddOpenAiServices();

            if (!isHeadless)
            {
                builder.Services.AddNetCordServices();
            }

            builder.Services.AddHoyolabServices(builder.Environment);
            builder.Services.AddAppServices(isHeadless);
            builder.Services.AddMatchRecorderServices(builder.Configuration);
            builder.Services.AddForwardedHeadersConfiguration();
            builder.Services.AddHoyolabWebAuthRateLimiter();

            // Add services to the container.
            builder.Services.AddRazorComponents()
                .AddInteractiveServerComponents();
            builder.Services.AddFluentUIComponents();

            var app = builder.Build();

            app.UseForwardedHeaders();

            // Configure the HTTP request pipeline.
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Error", createScopeForErrors: true);
            }

            app.UseAntiforgery();
            app.UseRateLimiter();
            app.UseRequestTimeouts();

            app.MapStaticAssets();
            app.MapRazorComponents<App>()
                .AddInteractiveServerRenderMode()
                .RequireRateLimiting("razor-components");

            var matchRecorderFlagEnabled = builder.Configuration
                .GetValue<bool>($"{MatchRecorderOptions.ConfigurationSectionName}:Enabled");
            if (matchRecorderFlagEnabled)
            {
                app.MapGet("/api/matches/{id:guid}/export", async (
                    Guid id,
                    string? format,
                    MatchRecordService matchRecordService,
                    CardDefinitionRegistry registry,
                    CancellationToken ct
                ) =>
                {
                    var record = await matchRecordService.GetByIdAsync(id, includeEvents: true, ct);
                    if (record is null)
                    {
                        return Results.NotFound();
                    }

                    var document = MatchRecordMapper.ToTranscriptDocument(record, registry);
                    var normalizedFormat = (format ?? "json").Trim().ToLowerInvariant();
                    if (normalizedFormat is "notation" or "txt")
                    {
                        var notationBytes = Encoding.UTF8.GetBytes(document.CompactNotation);
                        return Results.File(notationBytes, "text/plain; charset=utf-8", $"match-{id:N}.txt");
                    }

                    var jsonBytes = Encoding.UTF8.GetBytes(MatchTranscriptSerializer.Serialize(document, indented: true));
                    return Results.File(jsonBytes, "application/json; charset=utf-8", $"match-{id:N}.json");
                });
            }

            if (!isHeadless)
            {
                app.AddSlashCommand(
                    name: "ping",
                    description: "Ping!",
                    handler: () => "Pong!"
                );

                app.AddDiscordBotModules();
            }

            app.MapDefaultEndpoints();

            return app;
        }

        internal static async Task<int> RunSeedAsync(
            string[] args,
            Action<HostApplicationBuilder>? configureBuilder = null
        )
        {
            var settings = new HostApplicationBuilderSettings
            {
                Args = args,
                EnvironmentName = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
                    ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            };
            var builder = Host.CreateApplicationBuilder(settings);
            builder.Configuration.AddOpenBaoConfiguration();
            configureBuilder?.Invoke(builder);

            if (builder.Environment.IsProduction())
            {
                Console.Error.WriteLine("Refusing to run '--seed' in Production environment.");
                return 1;
            }

            builder.Services
                .AddOptions<HoyolabMockOptions>()
                .BindConfiguration(HoyolabMockOptions.ConfigurationSectionName);

            builder.AddNpgsqlDbContext<AppDbContext>("gitcgnetcorddb", configureDbContextOptions: options =>
            {
                options.UseNpgsql(npgsql => npgsql.MigrationsAssembly("GitcgNetCord.MainApp"));
            });
            builder.Services.AddScoped<DevStatsSeeder>();

            using var host = builder.Build();
            using var scope = host.Services.CreateScope();

            var seeder = scope.ServiceProvider.GetRequiredService<DevStatsSeeder>();
            var mockOptions = scope.ServiceProvider.GetRequiredService<IOptions<HoyolabMockOptions>>().Value;
            var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DevStatsSeeder));

            var discordUserId = await DevStatsSeeder.ResolveTargetDiscordUserIdAsync(
                args,
                builder.Configuration,
                builder.Environment
            );

            var result = await seeder.SeedAsync(discordUserId, mockOptions);
            logger.LogInformation(
                "DevStatsSeeder completed for DiscordUserId={DiscordUserId}, GameUid={GameUid}: GameVersions={GameVersionsAdded}, CardSnapshots={CardSnapshotsAdded}, TrackedMatches={TrackedMatchesAdded}.",
                result.DiscordUserId,
                result.GameUid,
                result.GameVersionsAdded,
                result.CardSnapshotsAdded,
                result.TrackedMatchesAdded
            );

            return 0;
        }
    }
}
