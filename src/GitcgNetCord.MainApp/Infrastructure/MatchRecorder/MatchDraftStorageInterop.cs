using Microsoft.JSInterop;

namespace GitcgNetCord.MainApp.Infrastructure.MatchRecorder;

/// <summary>
/// Typed JS interop wrapper for collocated MatchRecorder.razor.js localStorage draft autosave.
/// </summary>
public sealed class MatchDraftStorageInterop(IJSRuntime jsRuntime) : IAsyncDisposable
{
    private const string ModulePath = "./Components/Pages/Matches/MatchRecorder.razor.js";
    private IJSObjectReference? _module;

    private async ValueTask<IJSObjectReference?> GetModuleAsync()
    {
        if (_module is not null)
        {
            return _module;
        }

        try
        {
            _module = await jsRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath);
            return _module;
        }
        catch (JSDisconnectedException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    public async ValueTask SaveDraftAsync(string key, string jsonPayload)
    {
        try
        {
            var module = await GetModuleAsync();
            if (module is null) return;
            await module.InvokeVoidAsync("saveDraft", key, jsonPayload);
        }
        catch (JSDisconnectedException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }

    public async ValueTask<string?> LoadDraftAsync(string key)
    {
        try
        {
            var module = await GetModuleAsync();
            if (module is null) return null;
            return await module.InvokeAsync<string?>("loadDraft", key);
        }
        catch (JSDisconnectedException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    public async ValueTask ClearDraftAsync(string key)
    {
        try
        {
            var module = await GetModuleAsync();
            if (module is null) return;
            await module.InvokeVoidAsync("clearDraft", key);
        }
        catch (JSDisconnectedException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            try
            {
                await _module.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
            }
        }
    }
}
