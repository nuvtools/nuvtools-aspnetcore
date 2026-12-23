using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using NuvTools.AspNetCore.Blazor.Components;
using NuvTools.AspNetCore.Tests.Fakes;

namespace NuvTools.AspNetCore.Tests.Blazor;

[TestFixture]
public class NuvCameraTests
{
    private const string ModulePath = "./_content/NuvTools.AspNetCore.Blazor/camera.js";

    private FakeJSRuntime _js = null!;
    private FakeJSObjectReference _instance = null!;
    private ServiceProvider _services = null!;
    private TestRenderer _renderer = null!;

    /// <summary>What the instance answers to "start": null means the stream went live.</summary>
    private CameraError? _startError;

    /// <summary>What the instance answers to "capture".</summary>
    private CaptureTransfer? _capture;

    [SetUp]
    public void SetUp()
    {
        _startError = null;
        _capture = null;
        _js = new FakeJSRuntime();
        _instance = new FakeJSObjectReference
        {
            Respond = (id, _) => id switch
            {
                "start" => _startError,
                "capture" => _capture,
                _ => null
            }
        };
        _js.Module.Respond = (id, _) => id switch
        {
            "create" => _instance,
            "listDevices" => new[] { new CameraDevice("a", "Front"), new CameraDevice("b", null) },
            _ => null
        };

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

    private Task<NuvCamera> RenderAsync(params (string Name, object? Value)[] parameters) =>
        _renderer.RenderAsync<NuvCamera>(parameters.ToDictionary(p => p.Name, p => p.Value));

    private object? StartOption(string name) => Anonymous.Get(_instance.Calls.Last(c => c.Identifier == "start").Args[0], name);

    private object? CaptureOption(string name) => Anonymous.Get(_instance.Calls.Last(c => c.Identifier == "capture").Args[0], name);

    [Test]
    public async Task AutoStart_ImportsModule_CreatesInstance_AndStarts()
    {
        var camera = await RenderAsync();

        Assert.That(_js.Calls.Single().Args, Is.EqualTo(new object?[] { ModulePath }));
        var create = _js.Module.Calls.Single();
        Assert.That(create.Identifier, Is.EqualTo("create"));
        Assert.That(create.Args, Has.Length.EqualTo(2));
        Assert.That(create.Args, Has.All.InstanceOf<ElementReference>());
        Assert.That(_instance.Identifiers, Is.EqualTo(new[] { "start" }));
        Assert.That(camera.IsRunning, Is.True);
        Assert.That(_renderer.Exceptions, Is.Empty);
    }

    [Test]
    public async Task AutoStartOff_DoesNotTouchTheCamera()
    {
        var camera = await RenderAsync(("AutoStart", false));

        Assert.That(_js.Calls, Is.Empty);
        Assert.That(camera.IsRunning, Is.False);
    }

    [Test]
    public async Task Start_SendsTheRequestedConstraints()
    {
        await RenderAsync(("Width", 1280), ("Height", 720), ("FacingMode", CameraFacingMode.Environment),
            ("DeviceId", "cam-1"), ("Mirrored", true));

        Assert.Multiple(() =>
        {
            Assert.That(StartOption("width"), Is.EqualTo(1280));
            Assert.That(StartOption("height"), Is.EqualTo(720));
            Assert.That(StartOption("facingMode"), Is.EqualTo("environment"));
            Assert.That(StartOption("deviceId"), Is.EqualTo("cam-1"));
            Assert.That(StartOption("mirrored"), Is.EqualTo(true));
        });
    }

    [Test]
    public async Task Start_Defaults_AskForTheUserCamera()
    {
        await RenderAsync();

        Assert.Multiple(() =>
        {
            Assert.That(StartOption("width"), Is.Null);
            Assert.That(StartOption("height"), Is.Null);
            Assert.That(StartOption("facingMode"), Is.EqualTo("user"));
            Assert.That(StartOption("deviceId"), Is.Null);
            Assert.That(StartOption("mirrored"), Is.EqualTo(false));
        });
    }

    [Test]
    public async Task Start_Success_RaisesOnStarted()
    {
        var started = 0;

        await RenderAsync(("OnStarted", EventCallback.Factory.Create(this, () => started++)));

        Assert.That(started, Is.EqualTo(1));
    }

    [Test]
    public async Task Start_Failure_RaisesOnError_AndIsNotRunning()
    {
        _startError = new CameraError("NotAllowedError", "Permission denied");
        var errors = new List<CameraError>();
        var started = 0;

        var camera = await RenderAsync(
            ("OnError", EventCallback.Factory.Create<CameraError>(this, errors.Add)),
            ("OnStarted", EventCallback.Factory.Create(this, () => started++)));

        Assert.That(errors, Is.EqualTo(new[] { _startError }));
        Assert.That(started, Is.Zero);
        Assert.That(camera.IsRunning, Is.False);
    }

    [Test]
    public async Task StartAsync_ReturnsWhetherTheStreamIsLive()
    {
        var camera = await RenderAsync(("AutoStart", false));

        Assert.That(await camera.StartAsync(), Is.True);

        _startError = new CameraError("NotFoundError", "No camera");
        Assert.That(await camera.StartAsync(), Is.False);
        Assert.That(camera.IsRunning, Is.False);
    }

    [Test]
    public async Task StartAsync_Twice_ReusesModuleAndInstance()
    {
        var camera = await RenderAsync();

        await camera.StartAsync();

        Assert.That(_js.ImportCount, Is.EqualTo(1));
        Assert.That(_js.Module.Identifiers, Is.EqualTo(new[] { "create" }));
        Assert.That(_instance.Identifiers, Is.EqualTo(new[] { "start", "start" }));
    }

    [Test]
    public async Task SwitchDeviceAsync_StartsOnThatDevice_WithoutChangingDeviceId()
    {
        var camera = await RenderAsync(("DeviceId", "first"));

        Assert.That(await camera.SwitchDeviceAsync("second"), Is.True);

        Assert.That(StartOption("deviceId"), Is.EqualTo("second"));
        Assert.That(camera.DeviceId, Is.EqualTo("first"));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public async Task SwitchDeviceAsync_BlankDevice_Throws(string? deviceId)
    {
        var camera = await RenderAsync(("AutoStart", false));

        Assert.That(async () => await camera.SwitchDeviceAsync(deviceId!), Throws.InstanceOf<ArgumentException>());
        Assert.That(_js.Calls, Is.Empty);
    }

    [Test]
    public async Task StopAsync_BeforeStart_DoesNothing()
    {
        var camera = await RenderAsync(("AutoStart", false));

        await camera.StopAsync();

        Assert.That(_js.Calls, Is.Empty);
    }

    [Test]
    public async Task StopAsync_AfterStart_StopsTheStream()
    {
        var camera = await RenderAsync();

        await camera.StopAsync();

        Assert.That(_instance.Identifiers, Is.EqualTo(new[] { "start", "stop" }));
        Assert.That(camera.IsRunning, Is.False);
    }

    [Test]
    public async Task CaptureAsync_BeforeStart_ReturnsNull()
    {
        var camera = await RenderAsync(("AutoStart", false));

        Assert.That(await camera.CaptureAsync(), Is.Null);
        Assert.That(_js.Calls, Is.Empty);
    }

    [TestCase(CameraImageFormat.Jpeg, "image/jpeg")]
    [TestCase(CameraImageFormat.Png, "image/png")]
    [TestCase(CameraImageFormat.Webp, "image/webp")]
    public async Task CaptureAsync_SendsTheFormatAsContentType(CameraImageFormat format, string contentType)
    {
        var camera = await RenderAsync(("Format", format));

        await camera.CaptureAsync();

        Assert.That(CaptureOption("contentType"), Is.EqualTo(contentType));
    }

    [Test]
    public async Task CaptureAsync_SendsSizeQualityAndMirroring()
    {
        var camera = await RenderAsync(("CaptureWidth", 640), ("CaptureHeight", 480), ("Quality", 0.5), ("Mirrored", true));

        await camera.CaptureAsync();

        Assert.Multiple(() =>
        {
            Assert.That(CaptureOption("width"), Is.EqualTo(640));
            Assert.That(CaptureOption("height"), Is.EqualTo(480));
            Assert.That(CaptureOption("quality"), Is.EqualTo(0.5));
            Assert.That(CaptureOption("mirrored"), Is.EqualTo(true));
        });
    }

    [Test]
    public async Task CaptureAsync_Frame_IsReturnedAndRaisesOnCaptured()
    {
        // The module hands the image over as a stream reference (sent in chunks, so its size is not
        // bound by the SignalR message limit), never as a data URL in the return value.
        var stream = new FakeJSStreamReference([1, 2, 3]);
        _capture = new CaptureTransfer { Stream = stream, ContentType = "image/jpeg", Width = 2, Height = 1 };
        var captured = new List<CameraCapture>();
        var camera = await RenderAsync(("OnCaptured", EventCallback.Factory.Create<CameraCapture>(this, captured.Add)));

        var result = await camera.CaptureAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result!.Bytes, Is.EqualTo(new byte[] { 1, 2, 3 }));
            Assert.That(result.DataUrl, Is.EqualTo("data:image/jpeg;base64,AQID"));
            Assert.That(result.Base64, Is.EqualTo("AQID"));
            Assert.That(result.ContentType, Is.EqualTo("image/jpeg"));
            Assert.That((result.Width, result.Height), Is.EqualTo((2, 1)));
            Assert.That(captured, Is.EqualTo(new[] { result }));
            Assert.That(stream.Disposed, Is.True);
        });
    }

    [Test]
    public async Task CaptureAsync_LargeFrame_IsReadWhole()
    {
        var image = new byte[5 * 1024 * 1024]; // far above the 32 KB a single SignalR message may carry
        image[^1] = 7;
        _capture = new CaptureTransfer { Stream = new FakeJSStreamReference(image), ContentType = "image/png" };
        var camera = await RenderAsync();

        var result = await camera.CaptureAsync();

        Assert.That(result!.Bytes, Is.EqualTo(image));
    }

    [Test]
    public async Task CaptureAsync_NoImageProduced_ReturnsNull()
    {
        _capture = new CaptureTransfer { Width = 2, Height = 1 }; // the browser could not encode the canvas
        var camera = await RenderAsync();

        Assert.That(await camera.CaptureAsync(), Is.Null);
    }

    [Test]
    public async Task CaptureAsync_NoFrameYet_DoesNotRaiseOnCaptured()
    {
        var captured = 0;
        var camera = await RenderAsync(("OnCaptured", EventCallback.Factory.Create<CameraCapture>(this, _ => captured++)));

        Assert.That(await camera.CaptureAsync(), Is.Null);
        Assert.That(captured, Is.Zero);
    }

    [Test]
    public async Task GetDevicesAsync_ListsDevices_WithoutStartingTheCamera()
    {
        var camera = await RenderAsync(("AutoStart", false));

        var devices = await camera.GetDevicesAsync();

        Assert.That(devices, Is.EqualTo(new[] { new CameraDevice("a", "Front"), new CameraDevice("b", null) }));
        Assert.That(_js.Module.Identifiers, Is.EqualTo(new[] { "listDevices" }));
        Assert.That(_instance.Calls, Is.Empty);
    }

    [Test]
    public async Task DisposeAsync_DisposesInstanceAndModule()
    {
        var camera = await RenderAsync();

        await camera.DisposeAsync();

        Assert.That(_instance.Identifiers.Last(), Is.EqualTo("dispose"));
        Assert.That(_instance.Disposed, Is.True);
        Assert.That(_js.Module.Disposed, Is.True);
        Assert.That(camera.IsRunning, Is.False);
    }

    [Test]
    public async Task DisposeAsync_NeverStarted_DoesNothing()
    {
        var camera = await RenderAsync(("AutoStart", false));

        Assert.That(async () => await camera.DisposeAsync(), Throws.Nothing);
        Assert.That(_js.Calls, Is.Empty);
    }

    [Test]
    public async Task DisposeAsync_Twice_IsSafe()
    {
        var camera = await RenderAsync();

        await camera.DisposeAsync();

        Assert.That(async () => await camera.DisposeAsync(), Throws.Nothing);
        Assert.That(_instance.Calls.Count(c => c.Identifier == "dispose"), Is.EqualTo(1));
    }

    private static IEnumerable<Exception> CircuitGoneExceptions()
    {
        yield return new JSDisconnectedException("gone");
        yield return new ObjectDisposedException("runtime");
        yield return new OperationCanceledException();
    }

    [TestCaseSource(nameof(CircuitGoneExceptions))]
    public async Task DisposeAsync_CircuitGone_IsSwallowed(Exception exception)
    {
        var camera = await RenderAsync();
        _instance.Throw = exception;

        Assert.That(async () => await camera.DisposeAsync(), Throws.Nothing);
        Assert.That(camera.IsRunning, Is.False);
    }

    [Test]
    public async Task DisposeAsync_OtherFailure_Propagates()
    {
        var camera = await RenderAsync();
        _instance.Throw = new InvalidOperationException("boom");

        Assert.That(async () => await camera.DisposeAsync(), Throws.InvalidOperationException);
        Assert.That(camera.IsRunning, Is.False);
    }
}
