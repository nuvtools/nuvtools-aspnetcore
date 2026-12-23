using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using NuvTools.AspNetCore.Blazor.Extensions;
using NuvTools.AspNetCore.Blazor.JSInterop;
using NuvTools.AspNetCore.Blazor.Services;
using NuvTools.AspNetCore.Tests.Fakes;

namespace NuvTools.AspNetCore.Tests.Blazor;

[TestFixture]
public class StorageJsonTests
{
    private sealed record Order(int Id, DateTime At, decimal Total, string[] Tags, Dictionary<string, int> Counts);

    /// <summary>Real round trips: the fake keeps what setItem stores and getItem returns it.</summary>
    private static (LocalStorageService Service, Dictionary<string, string> Store) Create()
    {
        var store = new Dictionary<string, string>();
        var js = new FakeJSRuntime
        {
            Respond = (id, args) =>
            {
                switch (id)
                {
                    case "localStorage.setItem": store[(string)args[0]!] = (string)args[1]!; return null;
                    case "localStorage.getItem": return store.GetValueOrDefault((string)args[0]!);
                    default: return null;
                }
            }
        };
        return (new LocalStorageService(js), store);
    }

    [Test]
    public async Task ComplexObject_RoundTrips()
    {
        var (service, _) = Create();
        var order = new Order(7, new DateTime(2026, 12, 21, 10, 30, 0, DateTimeKind.Utc), 19.99m, ["a", "b"], new() { ["x"] = 1 });

        await service.SetItemAsync("order", order);
        var back = await service.GetItemAsync<Order>("order");

        Assert.That(back!.Id, Is.EqualTo(7));
        Assert.That(back.At, Is.EqualTo(order.At));
        Assert.That(back.Total, Is.EqualTo(19.99m));
        Assert.That(back.Tags, Is.EqualTo(new[] { "a", "b" }));
        Assert.That(back.Counts, Is.EqualTo(order.Counts));
    }

    [Test]
    public async Task String_IsStoredAsJson_NotRaw()
    {
        var (service, store) = Create();

        await service.SetItemAsync("name", "Ana");

        Assert.That(store["name"], Is.EqualTo("\"Ana\""));
        Assert.That(await service.GetItemAsync<string>("name"), Is.EqualTo("Ana"));
        Assert.That(await service.GetItemAsStringAsync("name"), Is.EqualTo("\"Ana\""));
    }

    [Test]
    public async Task Null_IsStoredAsJsonNull()
    {
        var (service, store) = Create();

        await service.SetItemAsync<string?>("nothing", null);

        Assert.That(store["nothing"], Is.EqualTo("null"));
        Assert.That(await service.GetItemAsync<string>("nothing"), Is.Null);
        Assert.That(await service.ContainKeyAsync("nothing"), Is.True, "the key exists even though its value is null");
    }

    [TestCase(42)]
    [TestCase(-1)]
    public async Task Numbers_RoundTrip(int value)
    {
        var (service, _) = Create();

        await service.SetItemAsync("n", value);

        Assert.That(await service.GetItemAsync<int>("n"), Is.EqualTo(value));
    }

    [Test]
    public async Task Bool_And_Collections_RoundTrip()
    {
        var (service, _) = Create();

        await service.SetItemAsync("flag", true);
        await service.SetItemAsync("list", new List<int> { 1, 2, 3 });

        Assert.That(await service.GetItemAsync<bool>("flag"), Is.True);
        Assert.That(await service.GetItemAsync<List<int>>("list"), Is.EqualTo(new[] { 1, 2, 3 }));
    }

    [Test]
    public void InvalidJson_Throws()
    {
        var (service, store) = Create();
        store["bad"] = "{not json";

        Assert.That(async () => await service.GetItemAsync<Order>("bad"), Throws.InstanceOf<JsonException>());
    }

    [Test]
    public void RawStringStoredBySomeoneElse_CannotBeReadAsTyped()
    {
        var (service, store) = Create();
        store["raw"] = "plain text";

        Assert.That(async () => await service.GetItemAsync<string>("raw"), Throws.InstanceOf<JsonException>());
    }

    [Test]
    public async Task UnicodeAndQuotes_RoundTrip()
    {
        var (service, _) = Create();
        const string text = "ação \"quoted\" ✓ \n line";

        await service.SetItemAsync("t", text);

        Assert.That(await service.GetItemAsync<string>("t"), Is.EqualTo(text));
    }

    [Test]
    public async Task KeyAsync_SendsTheIndex()
    {
        var js = new FakeJSRuntime();

        await new SessionStorageService(js).KeyAsync(5);

        Assert.That(js.Calls.Single().Args, Is.EqualTo(new object?[] { 5 }));
    }

    [Test]
    public async Task ClearAndLength_TakeNoKey()
    {
        var js = new FakeJSRuntime();
        var service = new SessionStorageService(js);

        await service.ClearAsync();
        await service.LengthAsync();

        Assert.That(js.Calls[0].Args, Is.Empty);
        Assert.That(js.Calls[1].Identifier, Is.EqualTo("import"));
        Assert.That(js.Module.Calls.Single().Args, Is.EqualTo(new object?[] { "sessionStorage" }));
    }

    [Test]
    public async Task LengthAsync_ImportsTheModuleOnce_AndDisposeReleasesIt()
    {
        var js = new FakeJSRuntime();
        var service = new LocalStorageService(js);

        await service.DisposeAsync(); // nothing imported yet
        await service.LengthAsync();
        await service.LengthAsync();
        await service.DisposeAsync();

        Assert.That(js.ImportCount, Is.EqualTo(1));
        Assert.That(js.Module.Disposed, Is.True);
    }

    [Test]
    public async Task DisposeAsync_LostCircuit_IsSwallowed()
    {
        var js = new FakeJSRuntime();
        var service = new SessionStorageService(js);
        await service.LengthAsync();
        js.Module.Throw = new JSDisconnectedException("gone");

        Assert.That(async () => await service.DisposeAsync(), Throws.Nothing);
    }
}

[TestFixture]
public class LoadingServiceEdgeCaseTests
{
    [Test]
    public void OnChange_SeesTheNewState()
    {
        var service = new LoadingService();
        var seen = new List<bool>();
        service.OnChange += () => seen.Add(service.IsLoading);

        service.Show();
        service.Hide();

        Assert.That(seen, Is.EqualTo(new[] { true, false }));
    }

    [Test]
    public void ExtraHide_StillRaisesOnChange()
    {
        var service = new LoadingService();
        var changes = 0;
        service.OnChange += () => changes++;

        service.Hide();

        Assert.That(changes, Is.EqualTo(1));
        Assert.That(service.IsLoading, Is.False);
    }

    [Test]
    public void NoSubscribers_IsFine()
    {
        var service = new LoadingService();

        Assert.That(() => { service.Show(); service.Hide(); }, Throws.Nothing);
    }

    [Test]
    public void ManyHides_ThenOneShow_IsLoading()
    {
        var service = new LoadingService();

        for (var i = 0; i < 10; i++) service.Hide();
        service.Show();

        Assert.That(service.IsLoading, Is.True);
        service.Hide();
        Assert.That(service.IsLoading, Is.False);
    }

    [Test]
    public async Task NestedRunAsync_StaysLoadingUntilTheOuterEnds()
    {
        var service = new LoadingService();
        var afterInner = false;

        await service.RunAsync(async () =>
        {
            await service.RunAsync(() => Task.CompletedTask);
            afterInner = service.IsLoading;
        });

        Assert.That(afterInner, Is.True);
        Assert.That(service.IsLoading, Is.False);
    }

    [Test]
    public async Task ConcurrentRunAsync_EndsNotLoading()
    {
        var service = new LoadingService();
        var gate = new TaskCompletionSource();

        var runs = Enumerable.Range(0, 50).Select(_ => Task.Run(() => service.RunAsync(() => gate.Task))).ToArray();
        while (!service.IsLoading) await Task.Yield();
        gate.SetResult();
        await Task.WhenAll(runs);

        Assert.That(service.IsLoading, Is.False);
    }

    [Test]
    public void ConcurrentShowAndHide_Balance()
    {
        var service = new LoadingService();

        Parallel.For(0, 10_000, _ => service.Show());
        Assert.That(service.IsLoading, Is.True);

        Parallel.For(0, 10_000, _ => service.Hide());
        Assert.That(service.IsLoading, Is.False);
    }

    [Test]
    public async Task RunAsync_Cancelled_HidesAndRethrows()
    {
        var service = new LoadingService();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        Assert.That(async () => await service.RunAsync(() => Task.FromCanceled(cts.Token)), Throws.InstanceOf<TaskCanceledException>());
        Assert.That(service.IsLoading, Is.False);
    }

    [Test]
    public async Task RunAsync_RaisesOnChangeTwice()
    {
        var service = new LoadingService();
        var changes = 0;
        service.OnChange += () => changes++;

        await service.RunAsync(() => Task.CompletedTask);

        Assert.That(changes, Is.EqualTo(2));
    }
}

[TestFixture]
public class DownloadFileServiceEdgeCaseTests
{
    private const int ChunkSize = 24576;

    [Test]
    public async Task Stream_ExactlyOneChunk_SendsOneChunk()
    {
        var js = new FakeJSRuntime();

        await new DownloadFileService(js).DownloadFileAsync("one.bin", new MemoryStream(new byte[ChunkSize]));

        Assert.That(js.Module.Identifiers, Is.EqualTo(new[] { "addChunk", "downloadFromChunks" }));
    }

    [Test]
    public async Task Stream_OneByteOverAChunk_SendsTwoChunks()
    {
        var js = new FakeJSRuntime();

        await new DownloadFileService(js).DownloadFileAsync("two.bin", new MemoryStream(new byte[ChunkSize + 1]));

        Assert.That(js.Module.Calls.Count(c => c.Identifier == "addChunk"), Is.EqualTo(2));
        Assert.That(Convert.FromBase64String((string)js.Module.Calls[1].Args[1]!), Has.Length.EqualTo(1));
    }

    [Test]
    public async Task Stream_ChunksStayWithinTheSignalRLimit()
    {
        var js = new FakeJSRuntime();

        await new DownloadFileService(js).DownloadFileAsync("big.bin", new MemoryStream(new byte[ChunkSize * 5]));

        foreach (var chunk in js.Module.Calls.Where(c => c.Identifier == "addChunk"))
            Assert.That(((string)chunk.Args[1]!).Length, Is.LessThanOrEqualTo(32 * 1024));
    }

    [Test]
    public async Task Stream_EachDownloadHasItsOwnId()
    {
        var js = new FakeJSRuntime();
        var service = new DownloadFileService(js);

        await service.DownloadFileAsync("a.bin", new MemoryStream([1]));
        await service.DownloadFileAsync("b.bin", new MemoryStream([2]));

        var ids = js.Module.Calls.Where(c => c.Identifier == "downloadFromChunks").Select(c => c.Args[0]).ToArray();
        Assert.That(ids, Is.Unique);
    }

    /// <summary>A stream that hands out a few bytes per read, as a network stream may.</summary>
    private sealed class TricklingStream(byte[] data) : MemoryStream(data)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..Math.Min(buffer.Length, 5)], cancellationToken);
    }

    [Test]
    public async Task Stream_ShortReads_AreStillSentAsFullChunks()
    {
        var js = new FakeJSRuntime();
        var data = Enumerable.Range(0, ChunkSize + 7).Select(i => (byte)i).ToArray();

        await new DownloadFileService(js).DownloadFileAsync("slow.bin", new TricklingStream(data));

        var chunks = js.Module.Calls.Where(c => c.Identifier == "addChunk")
            .Select(c => Convert.FromBase64String((string)c.Args[1]!)).ToArray();
        Assert.That(chunks.Select(c => c.Length), Is.EqualTo(new[] { ChunkSize, 7 }));
        Assert.That(chunks.SelectMany(c => c), Is.EqualTo(data));
    }

    [Test]
    public void Stream_FailsMidway_DiscardsWhatWasSent_AndRethrows()
    {
        var js = new FakeJSRuntime();
        js.Module.Respond = (id, _) => id == "downloadFromChunks" ? throw new JSException("blocked") : null;

        Assert.That(async () => await new DownloadFileService(js).DownloadFileAsync("a.bin", new MemoryStream([1, 2, 3])),
            Throws.InstanceOf<JSException>().With.Message.EqualTo("blocked"));

        var calls = js.Module.Calls;
        Assert.That(calls.Select(c => c.Identifier), Is.EqualTo(new[] { "addChunk", "downloadFromChunks", "discard" }));
        Assert.That(calls[^1].Args, Is.EqualTo(new[] { calls[0].Args[0] }));
    }

    [Test]
    public async Task DisposeAsync_LostCircuit_IsSwallowed()
    {
        var js = new FakeJSRuntime();
        var service = new DownloadFileService(js);
        await service.DownloadFileAsync("a.bin", [1]);
        js.Module.Throw = new JSDisconnectedException("gone");

        Assert.That(async () => await service.DisposeAsync(), Throws.Nothing);
    }

    [Test]
    public async Task Stream_ReadsFromTheCurrentPosition()
    {
        var js = new FakeJSRuntime();
        var stream = new MemoryStream([1, 2, 3, 4]) { Position = 2 };

        await new DownloadFileService(js).DownloadFileAsync("tail.bin", stream, "application/x-tail");

        Assert.That(Convert.FromBase64String((string)js.Module.Calls[0].Args[1]!), Is.EqualTo(new byte[] { 3, 4 }));
        Assert.That(js.Module.Calls[^1].Args[1..], Is.EqualTo(new object?[] { "tail.bin", "application/x-tail" }));
    }

    [Test]
    public async Task Bytes_DefaultContentType_IsOctetStream()
    {
        var js = new FakeJSRuntime();

        await new DownloadFileService(js).DownloadFileAsync("a.bin", []);

        Assert.That(js.Module.Calls.Single().Args, Is.EqualTo(new object?[] { "a.bin", "", "application/octet-stream" }));
    }

    [Test]
    public async Task Text_CustomContentType_AndEncoding()
    {
        var js = new FakeJSRuntime();

        await new DownloadFileService(js).DownloadFileFromTextAsync("data.csv", "a;b\nç;1", Encoding.Latin1, "text/csv");

        var call = js.Module.Calls.Single();
        Assert.That(Convert.FromBase64String((string)call.Args[1]!), Is.EqualTo(Encoding.Latin1.GetBytes("a;b\nç;1")));
        Assert.That(call.Args[2], Is.EqualTo("text/csv"));
    }

    [Test]
    public void Text_NullText_Throws()
    {
        var service = new DownloadFileService(new FakeJSRuntime());

        Assert.That(async () => await service.DownloadFileFromTextAsync("a.txt", null!, Encoding.UTF8), Throws.ArgumentNullException);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("\t")]
    public void BlankFileName_IsRefused_BeforeAnyJS(string? fileName)
    {
        var js = new FakeJSRuntime();
        var service = new DownloadFileService(js);

        Assert.That(async () => await service.DownloadFileAsync(fileName!, [1]), Throws.InstanceOf<ArgumentException>());
        Assert.That(async () => await service.DownloadFileAsync(fileName!, new MemoryStream()), Throws.InstanceOf<ArgumentException>());
        Assert.That(async () => await service.DownloadFileFromTextAsync(fileName!, "x", Encoding.UTF8), Throws.InstanceOf<ArgumentException>());
        Assert.That(js.Calls, Is.Empty);
    }

    [Test]
    public async Task AfterDispose_TheModuleIsImportedAgain()
    {
        var js = new FakeJSRuntime();
        var service = new DownloadFileService(js);

        await service.DownloadFileAsync("a", [1]);
        await service.DisposeAsync();
        await service.DownloadFileAsync("b", [2]);

        Assert.That(js.ImportCount, Is.EqualTo(2));
    }

    [Test]
    public async Task DisposeAsync_Twice_IsSafe()
    {
        var service = new DownloadFileService(new FakeJSRuntime());
        await service.DownloadFileAsync("a", [1]);

        await service.DisposeAsync();

        Assert.That(async () => await service.DisposeAsync(), Throws.Nothing);
    }
}

[TestFixture]
public class ConfirmExitServiceEdgeCaseTests
{
    [Test]
    public async Task EnableDisableEnable_ImportsOnce_AndTogglesEachTime()
    {
        var js = new FakeJSRuntime();
        var service = new ConfirmExitService(js);

        await service.EnableAsync();
        await service.DisableAsync();
        await service.EnableAsync();

        Assert.That(js.ImportCount, Is.EqualTo(1));
        Assert.That(js.Module.Identifiers, Is.EqualTo(new[] { "enable", "disable", "enable" }));
        Assert.That(service.IsEnabled, Is.True);
    }

    [Test]
    public async Task DisableTwice_CallsDisableOnce()
    {
        var js = new FakeJSRuntime();
        var service = new ConfirmExitService(js);
        await service.EnableAsync();

        await service.DisableAsync();
        await service.DisableAsync();

        Assert.That(js.Module.Calls.Count(c => c.Identifier == "disable"), Is.EqualTo(1));
    }

    [Test]
    public async Task DisposeAsync_NeverUsed_DoesNothing()
    {
        var js = new FakeJSRuntime();

        await new ConfirmExitService(js).DisposeAsync();

        Assert.That(js.Calls, Is.Empty);
    }

    [Test]
    public async Task DisposeAsync_AfterDisable_DoesNotDisableAgain()
    {
        var js = new FakeJSRuntime();
        var service = new ConfirmExitService(js);
        await service.EnableAsync();
        await service.DisableAsync();

        await service.DisposeAsync();

        Assert.That(js.Module.Identifiers, Is.EqualTo(new[] { "enable", "disable" }));
        Assert.That(js.Module.Disposed, Is.True);
    }

    private static IEnumerable<Exception> CircuitGoneExceptions()
    {
        yield return new ObjectDisposedException("runtime");
        yield return new OperationCanceledException();
        yield return new TaskCanceledException();
    }

    [TestCaseSource(nameof(CircuitGoneExceptions))]
    public async Task DisposeAsync_CircuitGone_IsSwallowed(Exception exception)
    {
        var js = new FakeJSRuntime();
        var service = new ConfirmExitService(js);
        await service.EnableAsync();
        js.Module.Throw = exception;

        Assert.That(async () => await service.DisposeAsync(), Throws.Nothing);
        Assert.That(service.IsEnabled, Is.False);
    }

    [Test]
    public async Task DisposeAsync_OtherFailure_Propagates_ButResetsState()
    {
        var js = new FakeJSRuntime();
        var service = new ConfirmExitService(js);
        await service.EnableAsync();
        js.Module.Throw = new InvalidOperationException("boom");

        Assert.That(async () => await service.DisposeAsync(), Throws.InvalidOperationException);
        Assert.That(service.IsEnabled, Is.False);

        js.Module.Throw = null;
        await service.EnableAsync();
        Assert.That(js.ImportCount, Is.EqualTo(2), "the module is imported again after a failed dispose");
    }

    [Test]
    public async Task EnableAsync_Fails_StaysDisabled()
    {
        var js = new FakeJSRuntime();
        var service = new ConfirmExitService(js);
        await service.EnableAsync();
        await service.DisableAsync();
        js.Module.Throw = new JSException("blocked");

        Assert.That(async () => await service.EnableAsync(), Throws.InstanceOf<JSException>());
        Assert.That(service.IsEnabled, Is.False);
    }
}

[TestFixture]
public class BlazorRegistrationTests
{
    private static IEnumerable<TestCaseData> SingleRegistrations()
    {
        yield return new TestCaseData((Func<IServiceCollection, IServiceCollection>)(s => s.AddClipboardService()), typeof(IClipboardService), typeof(ClipboardService)).SetArgDisplayNames("Clipboard");
        yield return new TestCaseData((Func<IServiceCollection, IServiceCollection>)(s => s.AddLocalStorageService()), typeof(ILocalStorageService), typeof(LocalStorageService)).SetArgDisplayNames("LocalStorage");
        yield return new TestCaseData((Func<IServiceCollection, IServiceCollection>)(s => s.AddSessionStorageService()), typeof(ISessionStorageService), typeof(SessionStorageService)).SetArgDisplayNames("SessionStorage");
        yield return new TestCaseData((Func<IServiceCollection, IServiceCollection>)(s => s.AddLoadingService()), typeof(ILoadingService), typeof(LoadingService)).SetArgDisplayNames("Loading");
        yield return new TestCaseData((Func<IServiceCollection, IServiceCollection>)(s => s.AddDownloadFileService()), typeof(IDownloadFileService), typeof(DownloadFileService)).SetArgDisplayNames("DownloadFile");
        yield return new TestCaseData((Func<IServiceCollection, IServiceCollection>)(s => s.AddConfirmExitService()), typeof(IConfirmExitService), typeof(ConfirmExitService)).SetArgDisplayNames("ConfirmExit");
    }

    [TestCaseSource(nameof(SingleRegistrations))]
    public void EachAdd_RegistersOnlyItsOwnService(Func<IServiceCollection, IServiceCollection> add, Type service, Type implementation)
    {
        var services = new ServiceCollection();

        var returned = add(services);

        Assert.That(returned, Is.SameAs(services));
        var descriptor = services.Single();
        Assert.That(descriptor.ServiceType, Is.EqualTo(service));
        Assert.That(descriptor.ImplementationType, Is.EqualTo(implementation));
        Assert.That(descriptor.Lifetime, Is.EqualTo(ServiceLifetime.Scoped));
    }

    [Test]
    public void AddBlazorServices_RegistersSixServices_AndChains()
    {
        var services = new ServiceCollection();

        Assert.That(services.AddBlazorServices(), Is.SameAs(services));
        Assert.That(services, Has.Count.EqualTo(6));
        Assert.That(services.Select(d => d.ServiceType), Is.Unique);
    }

    [Test]
    public async Task JSServices_ShareTheScopesRuntime()
    {
        var services = new ServiceCollection().AddScoped<FakeJSRuntime>().AddScoped<IJSRuntime>(sp => sp.GetRequiredService<FakeJSRuntime>());
        services.AddBlazorServices();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<IClipboardService>().WriteTextAsync("x");
        await scope.ServiceProvider.GetRequiredService<ILocalStorageService>().ClearAsync();

        Assert.That(scope.ServiceProvider.GetRequiredService<FakeJSRuntime>().Calls, Has.Count.EqualTo(2));
    }
}
