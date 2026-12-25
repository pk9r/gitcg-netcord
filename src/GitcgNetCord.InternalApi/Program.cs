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

            if (!useExternalBackingServices)
            {
                // Isolate in-memory test hosts from developer workstation user-secrets.
                ((IConfigurationBuilder)builder.Configuration).RemoveUserSecretsSources();
            }

            builder.Configuration.AddOpenBaoConfiguration();

            configureBuilder?.Invoke(builder);

            builder.Configuration.ValidateDiscordConfiguration(builder.Environment);
            var isHeadless = builder.Configuration.ShouldRunHeadless(builder.Environment);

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

            if (!isHeadless)
            {
                builder.Services.AddDiscordRest(options =>
                {
                    options.Token ??= builder.Configuration["Token"];
                });
            }

            builder.Services.AddHoyolabCoreServices(builder.Environment);
            builder.Services.AddDailyReportCoreServices();
            if (isHeadless)
            {
                builder.Services.AddHeadlessDailyReportCoreServices();
            }

            builder.Services.AddOpenApi();

            var app = builder.Build();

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
