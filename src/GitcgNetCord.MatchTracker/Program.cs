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

            builder.Configuration.ValidateDiscordConfiguration();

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

            builder.Services.AddDiscordRest(options =>
            {
                options.Token ??= builder.Configuration["Token"];
            });
            builder.Services.AddHttpClient();
            builder.Services.AddGitcgSkia();
            builder.Services.AddHoyolabCoreServices();
            builder.Services.AddMatchTrackingCoreServices();
            builder.Services.AddHostedService<MatchTrackingWorker>();

            var app = builder.Build();
            app.UseRequestTimeouts();
            app.MapDefaultEndpoints();
            return app;
        }
    }
}
