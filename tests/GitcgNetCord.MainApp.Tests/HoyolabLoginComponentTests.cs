using System.Text;
using System.Text.Json;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Components.Pages;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.MainApp.Infrastructure;
using HoyolabHttpClient;
using HoyolabHttpClient.Configuration;
using HoyolabHttpClient.Responses.GameRecordCard;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Infrastructure;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.FluentUI.AspNetCore.Components;
using Microsoft.JSInterop;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class HoyolabLoginComponentTests
{
    private sealed class TestWebHostEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "GitcgNetCord.MainApp";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = AppContext.BaseDirectory;
        public string EnvironmentName { get; set; } = "Production";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager(string uri = "https://bot.example.com/auth/hoyolab")
        {
            Initialize("https://bot.example.com/", uri);
        }

        protected override void NavigateToCore(string uri, NavigationOptions options)
        {
            Uri = ToAbsoluteUri(uri).ToString();
            NotifyLocationChanged(isInterceptedLink: false);
        }
    }

    private sealed class NoOpJsRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            ValueTask.FromResult(default(TValue)!);

        public ValueTask<TValue> InvokeAsync<TValue>(
            string identifier,
            CancellationToken cancellationToken,
            object?[]? args
        ) => ValueTask.FromResult(default(TValue)!);
    }

    private sealed class NoOpLinkNotifier : IHoyolabLinkNotifier
    {
        public Task<bool> NotifyAccountLinkedAsync(
            HoyolabWebAuthSession session,
            GameRecord gameRecord,
            Guid addedAccountId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(true);
    }

    private sealed class EmptyHttpHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK));
    }

    private sealed class SingleHandlerFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class GatedDistributedCache : IDistributedCache
    {
        private readonly MemoryDistributedCache _inner = new(Options.Create(new MemoryDistributedCacheOptions()));
        private TaskCompletionSource? _gate;

        public int GetCalls { get; private set; }

        public void BlockNextGets()
        {
            _gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public void ReleaseGets()
        {
            _gate?.TrySetResult();
        }

        public byte[]? Get(string key) => _inner.Get(key);

        public async Task<byte[]?> GetAsync(string key, CancellationToken token = default)
        {
            GetCalls++;
            if (_gate is { } gate)
            {
                await gate.Task.WaitAsync(token);
            }

            return await _inner.GetAsync(key, token);
        }

        public void Refresh(string key) => _inner.Refresh(key);
        public Task RefreshAsync(string key, CancellationToken token = default) => _inner.RefreshAsync(key, token);
        public void Remove(string key) => _inner.Remove(key);
        public Task RemoveAsync(string key, CancellationToken token = default) => _inner.RemoveAsync(key, token);

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) =>
            _inner.Set(key, value, options);

        public Task SetAsync(
            string key,
            byte[] value,
            DistributedCacheEntryOptions options,
            CancellationToken token = default
        ) => _inner.SetAsync(key, value, options, token);
    }

#pragma warning disable BL0006
    private sealed class TestRenderer(IServiceProvider serviceProvider, ILoggerFactory loggerFactory)
        : Renderer(serviceProvider, loggerFactory)
    {
        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        protected override void HandleException(Exception exception) =>
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception).Throw();

        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) =>
            Task.CompletedTask;

        public Task<int> MountAsync<TComponent>(ParameterView parameters) where TComponent : IComponent
        {
            var component = InstantiateComponent(typeof(TComponent));
            var componentId = AssignRootComponentId(component);
            return RenderRootComponentAsync(componentId, parameters).ContinueWith(
                t =>
                {
                    t.GetAwaiter().GetResult();
                    return componentId;
                },
                TaskScheduler.Default
            );
        }

        public Task UpdateAsync(int componentId, ParameterView parameters) =>
            RenderRootComponentAsync(componentId, parameters);

        public string GetMarkup(int componentId)
        {
            var sb = new StringBuilder();
            AppendSubtreeText(componentId, sb);
            return sb.ToString();
        }

        private void AppendSubtreeText(int componentId, StringBuilder sb)
        {
            var frames = GetCurrentRenderTreeFrames(componentId);
            for (var i = 0; i < frames.Count; i++)
            {
                ref readonly var frame = ref frames.Array[i];
                switch (frame.FrameType)
                {
                    case RenderTreeFrameType.Text:
                        sb.Append(frame.TextContent);
                        break;
                    case RenderTreeFrameType.Markup:
                        sb.Append(frame.MarkupContent);
                        break;
                    case RenderTreeFrameType.Component when frame.ComponentSubtreeLength > 0:
                        AppendSubtreeText(frame.ComponentId, sb);
                        break;
                }
            }
        }
    }
#pragma warning restore BL0006

    private sealed class SessionHost : IComponent
    {
        private RenderHandle _handle;
        private Action<SessionHost>? _onInitialized;

        public void Attach(RenderHandle renderHandle) => _handle = renderHandle;

        public Task SetParametersAsync(ParameterView parameters)
        {
            _onInitialized ??= parameters.GetValueOrDefault<Action<SessionHost>?>(nameof(OnReady));
            _onInitialized?.Invoke(this);
            Render();
            return Task.CompletedTask;
        }

        public Action<SessionHost>? OnReady => _onInitialized;

        public Task TriggerRenderAsync() => _handle.Dispatcher.InvokeAsync(Render);

        private void Render() => _handle.Render(builder =>
        {
            builder.OpenComponent<HoyolabLogin>(0);
            builder.CloseComponent();
        });
    }

    private sealed class InMemoryComponentStateStore : IPersistentComponentStateStore
    {
        private IDictionary<string, byte[]> _state = new Dictionary<string, byte[]>(StringComparer.Ordinal);

        public Task<IDictionary<string, byte[]>> GetPersistedStateAsync() =>
            Task.FromResult(_state);

        public Task PersistStateAsync(IReadOnlyDictionary<string, byte[]> state)
        {
            _state = new Dictionary<string, byte[]>(state, StringComparer.Ordinal);
            return Task.CompletedTask;
        }
    }

    private static ServiceProvider BuildServiceProvider(
        GatedDistributedCache cache,
        string initialUri = "https://bot.example.com/auth/hoyolab"
    )
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<IWebHostEnvironment>(new TestWebHostEnvironment());
        services.AddLogging();
        services.AddRazorComponents().AddInteractiveServerComponents();
        services.AddFluentUIComponents();

        services.AddSingleton<NavigationManager>(new TestNavigationManager(initialUri));
        services.AddSingleton<IJSRuntime>(new NoOpJsRuntime());

        var db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"HoyolabLoginComponent_{Guid.NewGuid()}")
                .Options
        );
        services.AddSingleton(db);
        services.AddSingleton(new DiscordUserService(db));
        services.AddSingleton<HoyolabAccountService>();

        var options = Options.Create(new HoyolabWebAuthOptions
        {
            PublicBaseUrl = "https://bot.example.com",
            SessionTtlMinutes = 5,
            MaxLoginAttemptsPerSession = 5,
            UserRateLimitMaxAttempts = 10,
            UserRateLimitWindowMinutes = 10
        });
        services.AddSingleton(options);
        services.AddSingleton<IDistributedCache>(cache);
        services.AddSingleton<HoyolabWebAuthSessionStore>();

        var handler = new EmptyHttpHandler();
        var hoyolab = new HoyolabHttpClientService(
            Options.Create(new HoyolabHttpClientOptions()),
            new HttpClient(handler, disposeHandler: false),
            new SingleHandlerFactory(handler)
        );
        services.AddSingleton(hoyolab);
        services.AddSingleton<IHoyolabLinkNotifier>(new NoOpLinkNotifier());
        services.AddSingleton<HoyolabWebAuthCompletionService>();
        services.AddScoped<HoyolabWebAuthWorkflowService>();

        return services.BuildServiceProvider();
    }

    private static string BuildAuthUri(string? sessionId) =>
        string.IsNullOrEmpty(sessionId)
            ? "https://bot.example.com/auth/hoyolab"
            : $"https://bot.example.com/auth/hoyolab?session={Uri.EscapeDataString(sessionId)}";

    [Fact]
    public async Task InitialRender_WhileSessionLookupPending_ShowsLoadingSpinnerThenExpiredWithoutFlashingLoginForm()
    {
        var cache = new GatedDistributedCache();
        cache.BlockNextGets();

        await using var provider = BuildServiceProvider(cache, BuildAuthUri("expired-token"));
        var loggerFactory = provider.GetRequiredService<ILoggerFactory>();
        await using var renderer = new HtmlRenderer(provider, loggerFactory);

        var (pendingHtml, finalHtml) = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = renderer.BeginRenderingComponent<HoyolabLogin>(ParameterView.Empty);
            var intermediate = root.ToHtmlString();

            cache.ReleaseGets();
            await root.QuiescenceTask;
            var completed = root.ToHtmlString();
            return (intermediate, completed);
        });

        Assert.Contains("Checking login link...", pendingHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("Link HoYoLAB Account", pendingHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("Privacy Notice", pendingHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("Sign In", pendingHtml, StringComparison.Ordinal);

        Assert.Contains("Login Link Expired or Unavailable", finalHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("Checking login link...", finalHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("Link HoYoLAB Account", finalHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("Sign In", finalHtml, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InitialRender_ValidPendingSession_ShowsLoadingSpinnerThenCredentialsForm()
    {
        var cache = new GatedDistributedCache();
        await using var tempProvider = BuildServiceProvider(cache);
        var store = tempProvider.GetRequiredService<HoyolabWebAuthSessionStore>();
        var session = await store.CreateSessionAsync(101UL, 202UL, "tok");

        await using var provider = BuildServiceProvider(cache, BuildAuthUri(session.SessionId));
        cache.BlockNextGets();
        var loggerFactory = provider.GetRequiredService<ILoggerFactory>();
        await using var renderer = new HtmlRenderer(provider, loggerFactory);

        var (pendingHtml, finalHtml) = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = renderer.BeginRenderingComponent<HoyolabLogin>(ParameterView.Empty);
            var intermediate = root.ToHtmlString();

            cache.ReleaseGets();
            await root.QuiescenceTask;
            var completed = root.ToHtmlString();
            return (intermediate, completed);
        });

        Assert.Contains("Checking login link...", pendingHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("Sign In", pendingHtml, StringComparison.Ordinal);

        Assert.Contains("Link HoYoLAB Account", finalHtml, StringComparison.Ordinal);
        Assert.Contains("Privacy Notice", finalHtml, StringComparison.Ordinal);
        Assert.Contains("Sign In", finalHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("Checking login link...", finalHtml, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PersistentState_RestoresExpiredSessionSynchronously_WithZeroExtraCacheReads()
    {
        var uri = BuildAuthUri("expired-token");
        var ssrCache = new GatedDistributedCache();
        await using var ssrProvider = BuildServiceProvider(ssrCache, uri);
        await using var ssrRenderer = new TestRenderer(ssrProvider, ssrProvider.GetRequiredService<ILoggerFactory>());
        var persistedStore = new InMemoryComponentStateStore();

        var ssrText = await ssrRenderer.Dispatcher.InvokeAsync(async () =>
        {
            var persistence = ssrProvider.GetRequiredService<ComponentStatePersistenceManager>();
            await persistence.RestoreStateAsync(persistedStore);

            var componentId = await ssrRenderer.MountAsync<HoyolabLogin>(ParameterView.Empty);
            await persistence.PersistStateAsync(persistedStore, ssrRenderer);
            return ssrRenderer.GetMarkup(componentId);
        });

        Assert.Contains("Login Link Expired or Unavailable", ssrText, StringComparison.Ordinal);
        Assert.Equal(1, ssrCache.GetCalls);

        // Circuit render restores persisted state and skips re-querying distributed cache
        var circuitCache = new GatedDistributedCache();
        circuitCache.BlockNextGets();
        await using var circuitProvider = BuildServiceProvider(circuitCache, uri);
        await using var circuitRenderer = new TestRenderer(circuitProvider, circuitProvider.GetRequiredService<ILoggerFactory>());

        var circuitText = await circuitRenderer.Dispatcher.InvokeAsync(async () =>
        {
            var persistence = circuitProvider.GetRequiredService<ComponentStatePersistenceManager>();
            await persistence.RestoreStateAsync(persistedStore);

            var componentId = await circuitRenderer.MountAsync<HoyolabLogin>(ParameterView.Empty);
            return circuitRenderer.GetMarkup(componentId);
        });

        Assert.Equal(0, circuitCache.GetCalls);
        Assert.Contains("Login Link Expired or Unavailable", circuitText, StringComparison.Ordinal);
        Assert.DoesNotContain("Checking login link...", circuitText, StringComparison.Ordinal);
        Assert.DoesNotContain("Link HoYoLAB Account", circuitText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InCircuitSessionIdChange_ResetsPreviousFormAndLoadsNewSession()
    {
        var cache = new GatedDistributedCache();
        await using var setupProvider = BuildServiceProvider(cache);
        var store = setupProvider.GetRequiredService<HoyolabWebAuthSessionStore>();
        var session = await store.CreateSessionAsync(101UL, 202UL, "tok");

        await using var provider = BuildServiceProvider(cache, BuildAuthUri(session.SessionId));
        var nav = provider.GetRequiredService<NavigationManager>();
        var loggerFactory = provider.GetRequiredService<ILoggerFactory>();
        await using var renderer = new HtmlRenderer(provider, loggerFactory);

        var (firstHtml, secondHtml) = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            SessionHost? host = null;
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(SessionHost.OnReady)] = new Action<SessionHost>(h => host = h)
            });

            var root = await renderer.RenderComponentAsync<SessionHost>(parameters);
            var initial = root.ToHtmlString();

            Assert.NotNull(host);
            nav.NavigateTo(BuildAuthUri("unknown-or-expired-session"));
            await host!.TriggerRenderAsync();
            await root.QuiescenceTask;
            var updated = root.ToHtmlString();
            return (initial, updated);
        });

        Assert.Contains("Link HoYoLAB Account", firstHtml, StringComparison.Ordinal);
        Assert.Contains("Login Link Expired or Unavailable", secondHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("Link HoYoLAB Account", secondHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("Sign In", secondHtml, StringComparison.Ordinal);
    }
}
