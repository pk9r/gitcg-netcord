using GitcgNetCord.Core.Configuration;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Components;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.MainApp.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.FluentUI.AspNetCore.Components;
using NetCord.Hosting.Services.ApplicationCommands;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Configuration.AddOpenBaoConfiguration();

builder.Configuration.ValidateDiscordConfiguration();

builder.AddRedisDistributedCache("redis");
builder.Services.AddHybridCache();

builder.AddNpgsqlDbContext<AppDbContext>("gitcgnetcorddb", configureDbContextOptions: options =>
{
    options.UseNpgsql(npgsql => npgsql.MigrationsAssembly("GitcgNetCord.MainApp"));
});

builder.AddOpenAiServices();

builder.Services.AddNetCordServices();
builder.Services.AddHoyolabServices();
builder.Services.AddAppServices();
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
    .RequireRateLimiting("hoyolab-web-auth");

app.AddSlashCommand(
    name: "ping",
    description: "Ping!",
    handler: () => "Pong!"
);

app.AddDiscordBotModules();

app.MapGet(
    pattern: "/api/",
    handler: () => "Hello World!"
);

app.MapDefaultEndpoints();

app.Run();
