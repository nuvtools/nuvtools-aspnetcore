using Microsoft.JSInterop;
using System.Text.Json;

namespace NuvTools.AspNetCore.Blazor.JSInterop;

/// <summary>
/// Provides JavaScript interop functionality for browser sessionStorage operations.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="SessionStorageService"/> class.
/// </remarks>
/// <param name="jsRuntime">The JavaScript runtime for interop operations.</param>
public sealed class SessionStorageService(IJSRuntime jsRuntime) : ISessionStorageService, IAsyncDisposable
{
    private readonly StorageModule _module = new(jsRuntime, "sessionStorage");

    /// <inheritdoc />
    public async ValueTask<T?> GetItemAsync<T>(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var json = await jsRuntime.InvokeAsync<string?>("sessionStorage.getItem", key).ConfigureAwait(false);
        return json is null ? default : JsonSerializer.Deserialize<T>(json);
    }

    /// <inheritdoc />
    public ValueTask<string?> GetItemAsStringAsync(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        return jsRuntime.InvokeAsync<string?>("sessionStorage.getItem", key);
    }

    /// <inheritdoc />
    public async ValueTask SetItemAsync<T>(string key, T value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var json = JsonSerializer.Serialize(value);
        await jsRuntime.InvokeVoidAsync("sessionStorage.setItem", key, json).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public ValueTask SetItemAsStringAsync(string key, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        return jsRuntime.InvokeVoidAsync("sessionStorage.setItem", key, value);
    }

    /// <inheritdoc />
    public ValueTask RemoveItemAsync(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        return jsRuntime.InvokeVoidAsync("sessionStorage.removeItem", key);
    }

    /// <inheritdoc />
    public ValueTask ClearAsync()
    {
        return jsRuntime.InvokeVoidAsync("sessionStorage.clear");
    }

    /// <inheritdoc />
    public ValueTask<int> LengthAsync()
    {
        return _module.LengthAsync();
    }

    /// <inheritdoc />
    public ValueTask<string?> KeyAsync(int index)
    {
        return jsRuntime.InvokeAsync<string?>("sessionStorage.key", index);
    }

    /// <inheritdoc />
    public async ValueTask<bool> ContainKeyAsync(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var value = await jsRuntime.InvokeAsync<string?>("sessionStorage.getItem", key).ConfigureAwait(false);
        return value is not null;
    }

    /// <summary>Releases the JavaScript module, when it was loaded.</summary>
    /// <returns>A <see cref="ValueTask"/> representing the asynchronous operation.</returns>
    public ValueTask DisposeAsync() => _module.DisposeAsync();
}
