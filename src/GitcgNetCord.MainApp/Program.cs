using System.Net;
using System.Threading.RateLimiting;
using GitcgNetCord.Core.Configuration;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp;
using GitcgNetCord.MainApp.Components;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.MainApp.Extensions;
using GitcgNetCord.MainApp.Infrastructure;
using HoyolabHttpClient.Configuration;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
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
            }
            else
            {
                builder.Services.AddDistributedMemoryCache();
            }

            builder.Services.AddHybridCache();
            builder.AddOpenAiServices();

            if (!isHeadless)
            {
                builder.Services.AddNetCordServices();
            }

            builder.Services.AddHoyolabServices(builder.Environment);
            builder.Services.AddAppServices(isHeadless);

            var trustAllProxies = builder.Configuration.GetValue<bool>("ForwardedHeaders:TrustAllProxies");
            builder.Services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                if (trustAllProxies)
                {
                    options.KnownIPNetworks.Clear();
                    options.KnownProxies.Clear();
                }
                else
                {
                    // Trust standard private/Docker bridge subnets in addition to default loopback proxies.
                    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("10.0.0.0"), 8));
                    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("172.16.0.0"), 12));
                    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("192.168.0.0"), 16));
                    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("fc00::"), 7));
                }
            });

            builder.Services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.AddPolicy("hoyolab-web-auth", httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = 20,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0,
                            AutoReplenishment = true
                        }
                    )
                );
            });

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
                .RequireRateLimiting("hoyolab-web-auth");

            if (!isHeadless)
            {
                app.AddSlashCommand(
                    name: "ping",
                    description: "Ping!",
                    handler: () => "Pong!"
                );

                app.AddDiscordBotModules();
            }

            app.MapGet(
                pattern: "/api/",
                handler: () => "Hello World!"
            );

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
