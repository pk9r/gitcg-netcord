using GitcgNetCord.Core.Configuration;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.InternalApi;
using GitcgNetCord.InternalApi.Endpoints;
using NetCord.Hosting.Rest;
using Scalar.AspNetCore;

var app = InternalApiHost.Build(args);
app.Run();

namespace GitcgNetCord.InternalApi
{
    public static class InternalApiHost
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
            builder.Services.AddHoyolabCoreServices();
            builder.Services.AddDailyReportCoreServices();
            builder.Services.AddOpenApi();

            var app = builder.Build();

            if (isHeadlessDev)
            {
                app.Logger.LogWarning(
                    "InternalApi started in headless Development mode (Discord:AllowHeadlessInDevelopment=true without Discord:Token). Discord REST delivery is disabled."
                );
            }

            if (app.Environment.IsDevelopment())
            {
                app.MapOpenApi();
                app.MapScalarApiReference(options =>
                {
                    options.WithTitle("GitcgNetCord Internal API Reference");
                });
            }

            app.UseRequestTimeouts();
            app.MapDailyReportEndpoints();
            app.MapDefaultEndpoints();
            return app;
        }
    }
}
