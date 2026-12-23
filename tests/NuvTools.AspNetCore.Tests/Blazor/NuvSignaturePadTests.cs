using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using NuvTools.AspNetCore.Blazor.Components;
using NuvTools.AspNetCore.Tests.Fakes;

namespace NuvTools.AspNetCore.Tests.Blazor;

[TestFixture]
public class NuvSignaturePadTests
{
    private const string ModulePath = "./_content/NuvTools.AspNetCore.Blazor/signaturepad.js";

    private FakeJSRuntime _js = null!;
    private FakeJSObjectReference _instance = null!;
    private ServiceProvider _services = null!;
    private TestRenderer _renderer = null!;

    private bool _empty = true;
    private CaptureTransfer? _capture;

    [SetUp]
    public void SetUp()
    {
        _empty = true;
        _capture = null;
        _js = new FakeJSRuntime();
        _instance = new FakeJSObjectReference
        {
            Respond = (id, _) => id switch
            {
                "isEmpty" => _empty,
                "capture" => _capture,
                _ => null
            }
        };
        _js.Module.Respond = (id, _) => id == "create" ? _instance : null;

        _services = new ServiceCollection().AddSingleton<IJSRuntime>(_js).BuildServiceProvider();
        _renderer = new TestRenderer(_services);
    }

    [TearDown]
    public async Task TearDown()
    {
        _renderer.Dispose();
        _instance.Throw = null;
        await _instance.DisposeAsync();
        await _services.DisposeAsync();
    }

    private Task<NuvSignaturePad> RenderAsync(params (string Name, object? Value)[] parameters) =>
        _renderer.RenderAsync<NuvSignaturePad>(parameters.ToDictionary(p => p.Name, p => p.Value));

    private JSCall Create => _js.Module.Calls.Single(c => c.Identifier == "create");

    [Test]
    public async Task FirstRender_ImportsModule_AndCreatesThePad()
    {
        await RenderAsync();

        Assert.That(_js.Calls.Single().Args, Is.EqualTo(new object?[] { ModulePath }));
        Assert.That(Create.Args, Has.Length.EqualTo(3));
        Assert.That(Create.Args[0], Is.InstanceOf<ElementReference>());
        Assert.That(Create.Args[2], Is.InstanceOf<DotNetObjectReference<NuvSignaturePad>>());
        Assert.That(_renderer.Exceptions, Is.Empty);
    }

    [Test]
    public async Task Create_SendsDefaultPen()
    {
        await RenderAsync();

        var options = Create.Args[1];
        Assert.Multiple(() =>
        {
            Assert.That(Anonymous.Get(options, "penColor"), Is.EqualTo("#111111"));
            Assert.That(Anonymous.Get(options, "penWidth"), Is.EqualTo(2.5));
            Assert.That(Anonymous.Get(options, "backgroundColor"), Is.EqualTo("#ffffff"));
        });
    }

    [Test]
    public async Task Create_SendsCustomPen_AndTransparentBackground()
    {
        await RenderAsync(("PenColor", "blue"), ("PenWidth", 4.0), ("BackgroundColor", null));

        var options = Create.Args[1];
        Assert.Multiple(() =>
        {
            Assert.That(Anonymous.Get(options, "penColor"), Is.EqualTo("blue"));
            Assert.That(Anonymous.Get(options, "penWidth"), Is.EqualTo(4.0));
            Assert.That(Anonymous.Get(options, "backgroundColor"), Is.Null);
        });
    }

    [Test]
    public async Task Methods_ReuseTheInstanceCreatedOnFirstRender()
    {
        var pad = await RenderAsync();

        await pad.ClearAsync();
        await pad.IsEmptyAsync();
        await pad.CaptureAsync();

        Assert.That(_js.ImportCount, Is.EqualTo(1));
        Assert.That(_js.Module.Identifiers, Is.EqualTo(new[] { "create" }));
        Assert.That(_instance.Identifiers, Is.EqualTo(new[] { "clear", "isEmpty", "capture" }));
    }

    [Test]
    public async Task IsEmptyAsync_ReturnsWhatThePadSays()
    {
        var pad = await RenderAsync();

        Assert.That(await pad.IsEmptyAsync(), Is.True);

        _empty = false;
        Assert.That(await pad.IsEmptyAsync(), Is.False);
    }

    [Test]
    public async Task CaptureAsync_ReturnsTheSignature_OrNullWhenEmpty()
    {
        var pad = await RenderAsync();

        Assert.That(await pad.CaptureAsync(), Is.Null);

        // The image arrives as a stream reference, sent in chunks, not as a data URL return value.
        var stream = new FakeJSStreamReference([1, 2, 3]);
        _capture = new CaptureTransfer { Stream = stream, ContentType = "image/png", Width = 300, Height = 100, Strokes = 2 };

        var signature = await pad.CaptureAsync();

        Assert.Multiple(() =>
        {
            Assert.That(signature!.Bytes, Is.EqualTo(new byte[] { 1, 2, 3 }));
            Assert.That(signature.DataUrl, Is.EqualTo("data:image/png;base64,AQID"));
            Assert.That(signature.ContentType, Is.EqualTo("image/png"));
            Assert.That((signature.Width, signature.Height, signature.Strokes), Is.EqualTo((300, 100, 2)));
            Assert.That(stream.Disposed, Is.True);
        });
    }

    [Test]
    public async Task NotifyStartedAsync_RaisesOnStarted()
    {
        var started = 0;
        var pad = await RenderAsync(("OnStarted", EventCallback.Factory.Create(this, () => started++)));

        await _renderer.Dispatcher.InvokeAsync(pad.NotifyStartedAsync);

        Assert.That(started, Is.EqualTo(1));
    }

    [Test]
    public void NotifyStartedAsync_IsCallableFromJS()
    {
        var method = typeof(NuvSignaturePad).GetMethod(nameof(NuvSignaturePad.NotifyStartedAsync))!;

        Assert.That(method.GetCustomAttributes(typeof(JSInvokableAttribute), false), Is.Not.Empty);
    }

    [Test]
    public async Task NotifyStartedAsync_WithoutHandler_DoesNothing()
    {
        var pad = await RenderAsync();

        Assert.That(async () => await _renderer.Dispatcher.InvokeAsync(pad.NotifyStartedAsync), Throws.Nothing);
    }

    [Test]
    public async Task DisposeAsync_DisposesInstanceModuleAndSelfReference()
    {
        var pad = await RenderAsync();
        var self = (DotNetObjectReference<NuvSignaturePad>)Create.Args[2]!;

        await pad.DisposeAsync();

        Assert.That(_instance.Identifiers.Last(), Is.EqualTo("dispose"));
        Assert.That(_instance.Disposed, Is.True);
        Assert.That(_js.Module.Disposed, Is.True);
        Assert.That(() => self.Value, Throws.InstanceOf<ObjectDisposedException>());
    }

    [Test]
    public async Task DisposeAsync_CircuitGone_IsSwallowed()
    {
        var pad = await RenderAsync();
        _instance.Throw = new JSDisconnectedException("gone");

        Assert.That(async () => await pad.DisposeAsync(), Throws.Nothing);
    }

    [Test]
    public async Task DisposeAsync_Twice_IsSafe()
    {
        var pad = await RenderAsync();

        await pad.DisposeAsync();

        Assert.That(async () => await pad.DisposeAsync(), Throws.Nothing);
        Assert.That(_instance.Calls.Count(c => c.Identifier == "dispose"), Is.EqualTo(1));
    }
}
