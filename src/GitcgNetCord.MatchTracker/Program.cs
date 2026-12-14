using GitcgNetCord.Core.Configuration;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MatchTracker;
using Microsoft.Extensions.DependencyInjection.Extensions;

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

            if (!useExternalBackingServices)
            {
                ((IConfigurationBuilder)builder.Configuration).RemoveUserSecretsSources();
            }

            builder.Configuration.AddOpenBaoConfiguration();
            configureBuilder?.Invoke(builder);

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

            builder.Services.AddHttpClient();
            builder.Services.AddHoyolabCoreServices(builder.Environment);
            builder.Services.AddMatchTrackingPollingCoreServices();

            if (useExternalBackingServices)
            {
                builder.Services.AddRedisStreamMatchNotificationDispatcher();
            }
            else
            {
                builder.Services.TryAddScoped<IMatchNotificationDispatcher, NullMatchNotificationDispatcher>();
            }

            builder.Services.AddHostedService<MatchTrackingWorker>();

            var app = builder.Build();
            app.UseRequestTimeouts();
            app.MapDefaultEndpoints();
            return app;
        }
    }
}
