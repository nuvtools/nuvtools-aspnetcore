using Microsoft.JSInterop;

namespace NuvTools.AspNetCore.Blazor.JSInterop;

/// <summary>
/// The <c>storage.js</c> module, imported on first use, for what the storage services cannot reach
/// by calling a browser function directly.
/// </summary>
internal sealed class StorageModule(IJSRuntime jsRuntime, string storageName) : IAsyncDisposable
{
    private const string ModulePath = "./_content/NuvTools.AspNetCore.Blazor/storage.js";

    private IJSObjectReference? _module;

    public async ValueTask<int> LengthAsync()
    {
        _module ??= await jsRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath).ConfigureAwait(false);
        return await _module.InvokeAsync<int>("length", storageName).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is null) return;

        try
        {
            await _module.DisposeAsync().ConfigureAwait(false);
        }
        catch (JSDisconnectedException) { }
        catch (ObjectDisposedException) { }
        catch (OperationCanceledException) { }
        finally
        {
            _module = null;
        }
    }
}
