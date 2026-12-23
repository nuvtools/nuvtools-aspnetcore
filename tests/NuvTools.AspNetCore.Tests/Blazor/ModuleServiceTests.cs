using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using NuvTools.AspNetCore.Blazor.Extensions;
using NuvTools.AspNetCore.Blazor.JSInterop;
using NuvTools.AspNetCore.Blazor.Services;
using NuvTools.AspNetCore.Tests.Fakes;

namespace NuvTools.AspNetCore.Tests.Blazor;

[TestFixture]
public class DownloadFileServiceTests
{
    private const string ModulePath = "./_content/NuvTools.AspNetCore.Blazor/download-file.js";

    [Test]
    public async Task DownloadFileAsync_Bytes_ImportsModuleAndSendsBase64()
    {
        var js = new FakeJSRuntime();
        var service = new DownloadFileService(js);

        await service.DownloadFileAsync("a.bin", [1, 2, 3], "application/x-test");

        Assert.That(js.Calls.Single().Args, Is.EqualTo(new object?[] { ModulePath }));
        var call = js.Module.Calls.Single();
        Assert.That(call.Identifier, Is.EqualTo("downloadBase64"));
        Assert.That(call.Args, Is.EqualTo(new object?[] { "a.bin", "AQID", "application/x-test" }));
    }

    [Test]
    public async Task DownloadFileAsync_ImportsModuleOnlyOnce()
    {
        var js = new FakeJSRuntime();
        var service = new DownloadFileService(js);

        await service.DownloadFileAsync("a.bin", [1]);
        await service.DownloadFileAsync("b.bin", [2]);

        Assert.That(js.ImportCount, Is.EqualTo(1));
        Assert.That(js.Module.Calls, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task DownloadFileAsync_Stream_SendsChunksThenDownloads()
    {
        var js = new FakeJSRuntime();
        var data = Enumerable.Range(0, 24576 * 2 + 100).Select(i => (byte)i).ToArray();

        await new DownloadFileService(js).DownloadFileAsync("big.bin", new MemoryStream(data));

        var calls = js.Module.Calls;
        Assert.That(calls.Select(c => c.Identifier),
            Is.EqualTo(new[] { "addChunk", "addChunk", "addChunk", "downloadFromChunks" }));
        var rebuilt = calls.Take(3).SelectMany(c => Convert.FromBase64String((string)c.Args[1]!)).ToArray();
        Assert.That(rebuilt, Is.EqualTo(data));
        Assert.That(calls[^1].Args[1..], Is.EqualTo(new object?[] { "big.bin", "application/octet-stream" }));
        Assert.That(calls.Select(c => c.Args[0]).Distinct().Count(), Is.EqualTo(1), "one id for the whole download");
    }

    [Test]
    public async Task DownloadFileAsync_EmptyStream_DownloadsWithoutChunks()
    {
        var js = new FakeJSRuntime();

        await new DownloadFileService(js).DownloadFileAsync("empty.txt", Stream.Null);

        Assert.That(js.Module.Calls.Single().Identifier, Is.EqualTo("downloadFromChunks"));
    }

    [Test]
    public async Task DownloadFileFromTextAsync_EncodesText()
    {
        var js = new FakeJSRuntime();

        await new DownloadFileService(js).DownloadFileFromTextAsync("t.txt", "olá", Encoding.UTF8);

        var call = js.Module.Calls.Single();
        Assert.That(Convert.FromBase64String((string)call.Args[1]!), Is.EqualTo(Encoding.UTF8.GetBytes("olá")));
        Assert.That(call.Args[2], Is.EqualTo("text/plain"));
    }

    [Test]
    public void DownloadFileAsync_InvalidArguments_Throw()
    {
        var service = new DownloadFileService(new FakeJSRuntime());

        Assert.That(async () => await service.DownloadFileAsync(" ", [1]), Throws.InstanceOf<ArgumentException>());
        Assert.That(async () => await service.DownloadFileAsync("a", (byte[])null!), Throws.ArgumentNullException);
        Assert.That(async () => await service.DownloadFileAsync("a", (Stream)null!), Throws.ArgumentNullException);
        Assert.That(async () => await service.DownloadFileFromTextAsync("a", "x", null!), Throws.ArgumentNullException);
    }

    [Test]
    public async Task DisposeAsync_DisposesImportedModule()
    {
        var js = new FakeJSRuntime();
        var service = new DownloadFileService(js);

        await service.DisposeAsync(); // nothing imported yet
        await service.DownloadFileAsync("a.bin", [1]);
        await service.DisposeAsync();

        Assert.That(js.Module.Disposed, Is.True);
    }
}

[TestFixture]
public class ConfirmExitServiceTests
{
    [Test]
    public async Task EnableAsync_CallsEnableOnce()
    {
        var js = new FakeJSRuntime();
        var service = new ConfirmExitService(js);

        await service.EnableAsync();
        await service.EnableAsync();

        Assert.That(service.IsEnabled, Is.True);
        Assert.That(js.Module.Calls.Select(c => c.Identifier), Is.EqualTo(new[] { "enable" }));
    }

    [Test]
    public async Task DisableAsync_BeforeEnable_DoesNothing()
    {
        var js = new FakeJSRuntime();
        var service = new ConfirmExitService(js);

        await service.DisableAsync();

        Assert.That(js.Calls, Is.Empty);
        Assert.That(service.IsEnabled, Is.False);
    }

    [Test]
    public async Task DisableAsync_AfterEnable_CallsDisable()
    {
        var js = new FakeJSRuntime();
        var service = new ConfirmExitService(js);

        await service.EnableAsync();
        await service.DisableAsync();

        Assert.That(service.IsEnabled, Is.False);
        Assert.That(js.Module.Calls.Select(c => c.Identifier), Is.EqualTo(new[] { "enable", "disable" }));
    }

    [Test]
    public async Task DisposeAsync_WhenEnabled_DisablesAndDisposes()
    {
        var js = new FakeJSRuntime();
        var service = new ConfirmExitService(js);
        await service.EnableAsync();

        await service.DisposeAsync();

        Assert.That(js.Module.Calls[^1].Identifier, Is.EqualTo("disable"));
        Assert.That(js.Module.Disposed, Is.True);
        Assert.That(service.IsEnabled, Is.False);
    }

    [Test]
    public async Task DisposeAsync_CircuitGone_SwallowsDisconnect()
    {
        var js = new FakeJSRuntime();
        var service = new ConfirmExitService(js);
        await service.EnableAsync();
        js.Module.Throw = new JSDisconnectedException("gone");

        Assert.That(async () => await service.DisposeAsync(), Throws.Nothing);
        Assert.That(service.IsEnabled, Is.False);
    }
}

[TestFixture]
public class BlazorServiceCollectionExtensionsTests
{
    [Test]
    public async Task AddBlazorServices_RegistersEveryServiceAsScoped()
    {
        var services = new ServiceCollection();
        services.AddScoped<IJSRuntime, FakeJSRuntime>();

        services.AddBlazorServices();

        var expected = new Dictionary<Type, Type>
        {
            [typeof(IClipboardService)] = typeof(ClipboardService),
            [typeof(ILocalStorageService)] = typeof(LocalStorageService),
            [typeof(ISessionStorageService)] = typeof(SessionStorageService),
            [typeof(ILoadingService)] = typeof(LoadingService),
            [typeof(IDownloadFileService)] = typeof(DownloadFileService),
            [typeof(IConfirmExitService)] = typeof(ConfirmExitService),
        };

        // ConfirmExitService and DownloadFileService are IAsyncDisposable only.
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        await using var scope = provider.CreateAsyncScope();

        foreach (var (service, implementation) in expected)
        {
            var descriptor = services.Single(d => d.ServiceType == service);
            Assert.That(descriptor.Lifetime, Is.EqualTo(ServiceLifetime.Scoped), service.Name);
            Assert.That(scope.ServiceProvider.GetRequiredService(service), Is.InstanceOf(implementation), service.Name);
        }
    }

    [Test]
    public void AddLoadingService_SharesStateWithinScope()
    {
        using var provider = new ServiceCollection().AddLoadingService().BuildServiceProvider();
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<ILoadingService>().Show();

        Assert.That(scope.ServiceProvider.GetRequiredService<ILoadingService>().IsLoading, Is.True);
        using var other = provider.CreateScope();
        Assert.That(other.ServiceProvider.GetRequiredService<ILoadingService>().IsLoading, Is.False);
    }
}
