using GitcgNetCord.Core.Configuration;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MatchTracker;
using GitcgSkia.Extensions;
using NetCord.Hosting.Rest;

var app = MatchTrackerHost.Build(args);
app.Run();

namespace GitcgNetCord.MatchTracker
{
    public static class MatchTrackerHost
    {
        public static WebApplication Build(
            string[] args,
            Action<WebApplicationBuilder>? configureBuilder = null,
            bool useExternalBackingServices = true
        )
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.AddServiceDefaults();

            builder.Configuration.AddOpenBaoConfiguration();
            configureBuilder?.Invoke(builder);

            builder.Configuration.ValidateDiscordConfiguration(builder.Environment);
            var isHeadlessDev = builder.Configuration.IsHeadlessDevelopmentMode(builder.Environment);

            if (useExternalBackingServices)
            {
                builder.AddRedisDistributedCache("redis");
                builder.Services.AddHybridCache();
                builder.AddNpgsqlDbContext<AppDbContext>("gitcgnetcorddb");
            }
            else
            {
                builder.Services.AddDistributedMemoryCache();
                builder.Services.AddHybridCache();
            }

            if (!isHeadlessDev)
            {
                builder.Services.AddDiscordRest(options =>
                {
                    options.Token ??= builder.Configuration["Token"];
                });
            }

            builder.Services.AddHttpClient();
            builder.Services.AddGitcgSkia();
            builder.Services.AddHoyolabCoreServices();
            builder.Services.AddMatchTrackingCoreServices();
            if (!isHeadlessDev)
            {
                builder.Services.AddHostedService<MatchTrackingWorker>();
            }

            var app = builder.Build();
            if (isHeadlessDev)
            {
                app.Logger.LogWarning(
                    "MatchTracker started in headless Development mode (Discord:AllowHeadlessInDevelopment=true without Discord:Token). Discord REST client and MatchTrackingWorker are disabled."
                );
            }
            app.UseRequestTimeouts();
            app.MapDefaultEndpoints();
            return app;
        }
    }
}
