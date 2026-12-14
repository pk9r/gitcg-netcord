using System.Threading.RateLimiting;
using GitcgNetCord.Core.Configuration;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp;
using GitcgNetCord.MainApp.Components;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.MainApp.Extensions;
using HoyolabHttpClient.Configuration;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.FluentUI.AspNetCore.Components;
using NetCord.Hosting.Services.ApplicationCommands;

if (MainAppHost.IsSeedInvocation(args))
{
    var exitCode = await MainAppHost.RunSeedAsync(args);
    return exitCode;
}

var app = MainAppHost.Build(args);
app.Run();
return 0;

namespace GitcgNetCord.MainApp
{
    public static class MainAppHost
    {
        public static bool IsSeedInvocation(string[] args) =>
            args.Any(arg => string.Equals(arg, "--seed", StringComparison.OrdinalIgnoreCase));

        internal static (ulong? DiscordUserId, string[] HostArgs) ParseSeedArguments(string[] args)
        {
            ulong? explicitDiscordUserId = null;
            var hostArgs = new List<string>(args.Length);

            for (var i = 0; i < args.Length; i++)
            {
                var arg = args[i];
                if (string.Equals(arg, "--seed", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (string.Equals(arg, "--discord-user-id", StringComparison.OrdinalIgnoreCase))
                {
                    if (i + 1 >= args.Length || !ulong.TryParse(args[i + 1], out var parsedId) || parsedId == 0)
                    {
                        throw new ArgumentException("Invalid or missing value for '--discord-user-id'. Expected a positive 64-bit Discord user ID.");
                    }

                    explicitDiscordUserId = parsedId;
                    i++;
                    continue;
                }

                const string prefix = "--discord-user-id=";
                if (arg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    var raw = arg[prefix.Length..];
                    if (!ulong.TryParse(raw, out var parsedId) || parsedId == 0)
                    {
                        throw new ArgumentException($"Invalid value '{raw}' for '--discord-user-id'. Expected a positive 64-bit Discord user ID.");
                    }

                    explicitDiscordUserId = parsedId;
                    continue;
                }

                hostArgs.Add(arg);
            }

            return (explicitDiscordUserId, hostArgs.ToArray());
        }

        public static async Task<int> RunSeedAsync(
            string[] args,
            Action<HostApplicationBuilder>? configureBuilder = null,
            bool useExternalBackingServices = true,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var (explicitDiscordUserId, hostArgs) = ParseSeedArguments(args);

                var fallbackEnv = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
                    ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");

                var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
                {
                    Args = hostArgs,
                    ApplicationName = typeof(MainAppHost).Assembly.GetName().Name,
                    EnvironmentName = string.IsNullOrWhiteSpace(fallbackEnv) ? null : fallbackEnv
                });

                builder.Configuration.AddOpenBaoConfiguration();
                configureBuilder?.Invoke(builder);

                if (builder.Environment.IsProduction())
                {
                    Console.Error.WriteLine("Refusing to run '--seed': seeding is strictly disabled in Production.");
                    return 1;
                }

                if (useExternalBackingServices)
                {
                    builder.AddNpgsqlDbContext<AppDbContext>("gitcgnetcorddb", configureDbContextOptions: options =>
                    {
                        options.UseNpgsql(npgsql => npgsql.MigrationsAssembly("GitcgNetCord.MainApp"));
                    });
                }

                builder.Services
                    .AddOptions<HoyolabMockOptions>()
                    .BindConfiguration(HoyolabMockOptions.ConfigurationSectionName);

                builder.Services.AddScoped<DevStatsSeeder>();

                using var host = builder.Build();
                using var scope = host.Services.CreateScope();
                var seeder = scope.ServiceProvider.GetRequiredService<DevStatsSeeder>();
                var result = await seeder.SeedAsync(explicitDiscordUserId, cancellationToken);

                Console.WriteLine(
                    $"Seeded database for Discord user {result.DiscordUserId} (UID {result.GameRoleId}): " +
                    $"{result.GameVersionsCount} versions, {result.CardSnapshotsCount} snapshots, {result.TrackedMatchesCount} matches."
                );
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Database seed failed: {ex.Message}");
                return 1;
            }
        }

        public static WebApplication Build(
            string[] args,
            Action<WebApplicationBuilder>? configureBuilder = null,
            bool useExternalBackingServices = true
        )
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                Args = args,
                ApplicationName = typeof(MainAppHost).Assembly.GetName().Name
            });

            builder.AddServiceDefaults();

            builder.Configuration.AddOpenBaoConfiguration();
            configureBuilder?.Invoke(builder);

            builder.Configuration.ValidateDiscordConfiguration(builder.Environment);
            var isHeadlessDev = builder.Configuration.IsHeadlessDevelopmentMode(builder.Environment);

            if (useExternalBackingServices)
            {
                builder.AddRedisDistributedCache("redis");
                builder.Services.AddHybridCache();

                builder.AddNpgsqlDbContext<AppDbContext>("gitcgnetcorddb", configureDbContextOptions: options =>
                {
                    options.UseNpgsql(npgsql => npgsql.MigrationsAssembly("GitcgNetCord.MainApp"));
                });
            }
            else
            {
                builder.Services.AddDistributedMemoryCache();
                builder.Services.AddHybridCache();
            }

            builder.AddOpenAiServices();

            if (!isHeadlessDev)
            {
                builder.Services.AddNetCordServices();
            }

            builder.Services.AddHoyolabServices();
            builder.Services.AddAppServices(includeDiscordServices: !isHeadlessDev);

            builder.Services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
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

            if (isHeadlessDev)
            {
                app.Logger.LogWarning(
                    "MainApp started in headless Development mode (Discord:AllowHeadlessInDevelopment=true without Discord:Token). Discord Gateway, bot modules, and discord_bot health check are disabled."
                );
            }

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

            if (!isHeadlessDev)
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
    }
}
