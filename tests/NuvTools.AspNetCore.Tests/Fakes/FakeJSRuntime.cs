using Microsoft.JSInterop;

namespace NuvTools.AspNetCore.Tests.Fakes;

/// <summary>A JS call as the fake saw it.</summary>
public sealed record JSCall(string Identifier, object?[] Args);

/// <summary>
/// Records every JS interop call and answers through <see cref="Respond"/>. Calls on an imported
/// module go to <see cref="Module"/>, a second recorder, so tests can tell them apart.
/// </summary>
public sealed class FakeJSRuntime : IJSRuntime
{
    public List<JSCall> Calls { get; } = [];

    /// <summary>Answers a call by identifier; null (default) answers default(T).</summary>
    public Func<string, object?[], object?>? Respond { get; set; }

    public FakeJSObjectReference Module { get; } = new();

    public int ImportCount => Calls.Count(c => c.Identifier == "import");

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
        Record<TValue>(identifier, args);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
        Record<TValue>(identifier, args);

    private ValueTask<TValue> Record<TValue>(string identifier, object?[]? args)
    {
        args ??= [];
        Calls.Add(new JSCall(identifier, args));

        if (identifier == "import")
            return ValueTask.FromResult((TValue)(object)Module);

        return ValueTask.FromResult(Respond?.Invoke(identifier, args) is TValue value ? value : default!);
    }
}

public sealed class FakeJSObjectReference : IJSObjectReference
{
    public List<JSCall> Calls { get; } = [];

    public bool Disposed { get; private set; }

    /// <summary>When set, every call throws it (to simulate a lost circuit).</summary>
    public Exception? Throw { get; set; }

    /// <summary>Answers a call by identifier; null (default) answers default(T).</summary>
    public Func<string, object?[], object?>? Respond { get; set; }

    public IEnumerable<string> Identifiers => Calls.Select(c => c.Identifier);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
        Record<TValue>(identifier, args);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
        Record<TValue>(identifier, args);

    private ValueTask<TValue> Record<TValue>(string identifier, object?[]? args)
    {
        if (Throw is not null) throw Throw;
        args ??= [];
        Calls.Add(new JSCall(identifier, args));
        return ValueTask.FromResult(Respond?.Invoke(identifier, args) is TValue value ? value : default!);
    }

    public ValueTask DisposeAsync()
    {
        if (Throw is not null) throw Throw;
        Disposed = true;
        return ValueTask.CompletedTask;
    }
}

/// <summary>A blob handed over by a module, as the stream reference the framework would give.</summary>
public sealed class FakeJSStreamReference(byte[] content) : IJSStreamReference
{
    public bool Disposed { get; private set; }

    public long Length => content.Length;

    public ValueTask<Stream> OpenReadStreamAsync(long maxAllowedSize = 512000, CancellationToken cancellationToken = default)
    {
        if (content.Length > maxAllowedSize) throw new ArgumentOutOfRangeException(nameof(maxAllowedSize));
        return ValueTask.FromResult<Stream>(new MemoryStream(content));
    }

    public ValueTask DisposeAsync()
    {
        Disposed = true;
        return ValueTask.CompletedTask;
    }
}
