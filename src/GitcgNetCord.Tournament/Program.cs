using GitcgNetCord.Tournament.Components;
using GitcgNetCord.Tournament.Components.StarCup.Models;
using Microsoft.FluentUI.AspNetCore.Components;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddFluentUIComponents();

// In-memory mock hub simulating RedisTournamentStateBus for standalone UI preview.
// Replaced by RedisTournamentStateBus + scoped token auth after foundation PR #105 lands.
builder.Services.AddSingleton<StarCupMockBroadcastState>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

await app.RunAsync();
